using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace PixelFrontier.Core
{
    public readonly struct SaveOperationResult
    {
        public bool Success { get; }
        public string PrimaryPath { get; }
        public string BackupPath { get; }
        public string Checksum { get; }
        public string ErrorMessage { get; }

        public SaveOperationResult(bool success, string primaryPath, string backupPath, string checksum, string errorMessage)
        {
            Success = success;
            PrimaryPath = primaryPath;
            BackupPath = backupPath;
            Checksum = checksum;
            ErrorMessage = errorMessage;
        }
    }

    public readonly struct SaveLoadResult
    {
        public bool Success { get; }
        public bool LoadedFromBackup { get; }
        public bool CreatedNew { get; }
        public PlayerSaveData Data { get; }
        public string SourcePath { get; }
        public string ErrorMessage { get; }

        public SaveLoadResult(bool success, bool loadedFromBackup, bool createdNew, PlayerSaveData data, string sourcePath, string errorMessage)
        {
            Success = success;
            LoadedFromBackup = loadedFromBackup;
            CreatedNew = createdNew;
            Data = data;
            SourcePath = sourcePath;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// Handles atomic JSON persistence (.tmp write -> SHA-256 checksum verification -> atomic replace)
    /// and automatic recovery from .bak files under <see cref="Application.persistentDataPath"/>.
    /// </summary>
    public sealed class SaveSystem
    {
        public const string DefaultSlotName = "save_slot_0";
        private const int CurrentEnvelopeVersion = 1;

        [Serializable]
        private sealed class SaveEnvelope
        {
            public int envelopeVersion = CurrentEnvelopeVersion;
            public string sha256Checksum;
            public string payloadJson;
        }

        private static readonly UTF8Encoding Utf8NoBom = new(false);

        /// <summary>
        /// Optional base directory override for automated tests so default SaveSystem
        /// instances (including 00_Boot GameManager.Awake) never touch Application.persistentDataPath.
        /// </summary>
        public static string TestBaseDirectoryOverride { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTestBaseDirectoryOverride()
        {
            TestBaseDirectoryOverride = null;
        }

        public string SaveDirectory { get; }

        public SaveSystem(string baseDirectory = null)
        {
            if (!string.IsNullOrWhiteSpace(baseDirectory))
            {
                SaveDirectory = baseDirectory;
            }
            else if (!string.IsNullOrWhiteSpace(TestBaseDirectoryOverride))
            {
                SaveDirectory = TestBaseDirectoryOverride;
            }
            else
            {
                SaveDirectory = Path.Combine(Application.persistentDataPath, "Saves");
            }
        }

        public string GetPrimaryPath(string slotName = DefaultSlotName)
        {
            return Path.Combine(SaveDirectory, $"{SanitizeSlotName(slotName)}.json");
        }

        public string GetTempPath(string slotName = DefaultSlotName)
        {
            return $"{GetPrimaryPath(slotName)}.tmp";
        }

        public string GetBackupPath(string slotName = DefaultSlotName)
        {
            return $"{GetPrimaryPath(slotName)}.bak";
        }

        public string GetPreCloudBackupPath(string slotName = DefaultSlotName)
        {
            return $"{GetPrimaryPath(slotName)}.precloud.bak";
        }

        public bool CreatePreCloudBackup(string slotName = DefaultSlotName)
        {
            string primaryPath = GetPrimaryPath(slotName);
            if (!File.Exists(primaryPath)) return false;

            try
            {
                string preCloudPath = GetPreCloudBackupPath(slotName);
                File.Copy(primaryPath, preCloudPath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Failed to create pre-cloud backup: {ex.Message}");
                return false;
            }
        }

        public bool HasSave(string slotName = DefaultSlotName)
        {
            return File.Exists(GetPrimaryPath(slotName)) || File.Exists(GetBackupPath(slotName));
        }

        public SaveOperationResult Save(PlayerSaveData data, string slotName = DefaultSlotName, bool updateTimestamp = true)
        {
            if (data == null)
            {
                return new SaveOperationResult(false, string.Empty, string.Empty, string.Empty, "Save data cannot be null.");
            }

            string primaryPath = GetPrimaryPath(slotName);
            string tempPath = GetTempPath(slotName);
            string backupPath = GetBackupPath(slotName);

            try
            {
                Directory.CreateDirectory(SaveDirectory);

                data.schemaVersion = PlayerSaveData.CurrentSchemaVersion;
                if (updateTimestamp)
                {
                    data.lastSavedUtcUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                }

                string payloadJson = JsonUtility.ToJson(data, false);
                string expectedChecksum = ComputeSha256Hex(payloadJson);

                var envelope = new SaveEnvelope
                {
                    envelopeVersion = CurrentEnvelopeVersion,
                    sha256Checksum = expectedChecksum,
                    payloadJson = payloadJson
                };

                string envelopeJson = JsonUtility.ToJson(envelope, true);

                // Write to .tmp and flush to OS buffers before validating.
                WriteAllTextAndFlush(tempPath, envelopeJson);

                // Validate .tmp by re-reading from disk and verifying SHA-256 + deserialization.
                if (!TryReadAndValidateFile(tempPath, out _, out string readChecksum, out string validateError) ||
                    !string.Equals(readChecksum, expectedChecksum, StringComparison.Ordinal))
                {
                    TryDeleteQuietly(tempPath);
                    return new SaveOperationResult(
                        false,
                        primaryPath,
                        backupPath,
                        string.Empty,
                        $"Temp file verification failed: {validateError ?? "Checksum mismatch."}");
                }

                // Atomically promote .tmp -> .json while preserving the previous valid .json as .bak.
                if (File.Exists(primaryPath))
                {
                    ReplaceWithBackup(tempPath, primaryPath, backupPath);
                }
                else
                {
                    File.Move(tempPath, primaryPath);
                    File.Copy(primaryPath, backupPath, overwrite: true);
                }

                return new SaveOperationResult(true, primaryPath, backupPath, expectedChecksum, null);
            }
            catch (Exception ex)
            {
                TryDeleteQuietly(tempPath);
                return new SaveOperationResult(false, primaryPath, backupPath, string.Empty, ex.Message);
            }
        }

        public SaveLoadResult Load(string slotName = DefaultSlotName)
        {
            string primaryPath = GetPrimaryPath(slotName);
            string backupPath = GetBackupPath(slotName);

            bool primaryExists = File.Exists(primaryPath);
            string primaryError = null;

            if (primaryExists)
            {
                if (TryReadAndValidateFile(primaryPath, out PlayerSaveData primaryData, out _, out primaryError))
                {
                    return new SaveLoadResult(true, false, false, primaryData, primaryPath, null);
                }
            }

            bool backupExists = File.Exists(backupPath);
            string backupError = null;

            if (backupExists)
            {
                if (TryReadAndValidateFile(backupPath, out PlayerSaveData backupData, out _, out backupError))
                {
                    // Auto-repair primary from validated backup without destroying .bak.
                    TryRepairPrimaryFromBackup(backupPath, primaryPath, GetTempPath(slotName));

                    string reason = primaryExists
                        ? $"Primary save corrupted ({primaryError}). Recovered from backup."
                        : "Primary save missing. Recovered from backup.";

                    Debug.LogWarning($"[SaveSystem] {reason} ({backupPath})");
                    return new SaveLoadResult(true, true, false, backupData, backupPath, reason);
                }
            }

            if (!primaryExists && !backupExists)
            {
                return new SaveLoadResult(true, false, true, PlayerSaveData.CreateDefault(), primaryPath, null);
            }

            string combinedError = $"Failed to load save slot '{SanitizeSlotName(slotName)}'. " +
                                   $"Primary error: {primaryError ?? "not found"}. " +
                                   $"Backup error: {backupError ?? "not found"}.";
            return new SaveLoadResult(false, false, false, null, primaryPath, combinedError);
        }

        public void DeleteSave(string slotName = DefaultSlotName)
        {
            TryDeleteQuietly(GetPrimaryPath(slotName));
            TryDeleteQuietly(GetBackupPath(slotName));
            TryDeleteQuietly(GetTempPath(slotName));
        }

        public static string ComputeSha256Hex(string input)
        {
            byte[] bytes = Utf8NoBom.GetBytes(input ?? string.Empty);
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(bytes);

            var sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static string SanitizeSlotName(string slotName)
        {
            if (string.IsNullOrWhiteSpace(slotName))
            {
                return DefaultSlotName;
            }

            var sb = new StringBuilder(slotName.Length);
            for (int i = 0; i < slotName.Length; i++)
            {
                char c = slotName[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }

            return sb.Length > 0 ? sb.ToString() : DefaultSlotName;
        }

        private static void WriteAllTextAndFlush(string path, string content)
        {
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(fs, Utf8NoBom);
            writer.Write(content);
            writer.Flush();
            fs.Flush(flushToDisk: true);
        }

        private static void ReplaceWithBackup(string tempPath, string primaryPath, string backupPath)
        {
            try
            {
                File.Replace(tempPath, primaryPath, backupPath, ignoreMetadataErrors: true);
            }
            catch (PlatformNotSupportedException)
            {
                FallbackReplaceWithBackup(tempPath, primaryPath, backupPath);
            }
            catch (IOException)
            {
                FallbackReplaceWithBackup(tempPath, primaryPath, backupPath);
            }
        }

        private static void FallbackReplaceWithBackup(string tempPath, string primaryPath, string backupPath)
        {
            if (File.Exists(primaryPath))
            {
                File.Copy(primaryPath, backupPath, overwrite: true);
                File.Delete(primaryPath);
            }
            File.Move(tempPath, primaryPath);
        }

        private static void TryRepairPrimaryFromBackup(string backupPath, string primaryPath, string tempPath)
        {
            try
            {
                string backupContent = File.ReadAllText(backupPath, Utf8NoBom);
                WriteAllTextAndFlush(tempPath, backupContent);

                if (File.Exists(primaryPath))
                {
                    File.Delete(primaryPath);
                }
                File.Move(tempPath, primaryPath);
            }
            catch (Exception ex)
            {
                TryDeleteQuietly(tempPath);
                Debug.LogWarning($"[SaveSystem] Could not auto-repair primary save from backup: {ex.Message}");
            }
        }

        private static bool TryReadAndValidateFile(
            string filePath,
            out PlayerSaveData data,
            out string checksum,
            out string errorMessage)
        {
            data = null;
            checksum = null;
            errorMessage = null;

            try
            {
                string rawJson = File.ReadAllText(filePath, Utf8NoBom);
                if (string.IsNullOrWhiteSpace(rawJson))
                {
                    errorMessage = "File is empty.";
                    return false;
                }

                SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(rawJson);
                if (envelope == null || string.IsNullOrEmpty(envelope.payloadJson) || string.IsNullOrEmpty(envelope.sha256Checksum))
                {
                    errorMessage = "Invalid save envelope structure.";
                    return false;
                }

                string actualChecksum = ComputeSha256Hex(envelope.payloadJson);
                if (!string.Equals(actualChecksum, envelope.sha256Checksum, StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "SHA-256 checksum mismatch.";
                    return false;
                }

                PlayerSaveData parsed = JsonUtility.FromJson<PlayerSaveData>(envelope.payloadJson);
                if (parsed == null)
                {
                    errorMessage = "Failed to deserialize PlayerSaveData.";
                    return false;
                }

                data = parsed;
                checksum = actualChecksum;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static void TryDeleteQuietly(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Intentionally ignored during cleanup.
            }
        }
    }
}
