using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PixelFrontier.Core.CloudSave
{
    /// <summary>
    /// In-memory mock Cloud Save provider used for EditMode tests and safe offline fallback
    /// when no Unity Project ID or internet connection is available.
    /// </summary>
    public sealed class LocalMockCloudSaveProvider : ICloudSaveProvider
    {
        private readonly Dictionary<string, string> _store = new();
        private bool _isAvailable;
        private string _unavailableReason;

        public string ProviderName => "LocalMock";
        public bool IsAvailable => _isAvailable;
        public string UnavailableReason => _unavailableReason;

        public LocalMockCloudSaveProvider(bool isAvailable = true, string unavailableReason = "")
        {
            _isAvailable = isAvailable;
            _unavailableReason = unavailableReason ?? string.Empty;
        }

        public void SetAvailability(bool available, string reason = "")
        {
            _isAvailable = available;
            _unavailableReason = reason ?? string.Empty;
        }

        public void SeedSave(string slotKey, PlayerSaveData data)
        {
            if (string.IsNullOrWhiteSpace(slotKey) || data == null) return;
            _store[slotKey] = JsonUtility.ToJson(data);
        }

        public void Clear()
        {
            _store.Clear();
        }

        public Task<CloudSaveOpResult> UploadSaveAsync(string slotKey, PlayerSaveData data, CancellationToken cancellationToken = default)
        {
            if (!_isAvailable)
            {
                return Task.FromResult(new CloudSaveOpResult(false, string.IsNullOrEmpty(_unavailableReason) ? "Modo offline activo." : _unavailableReason));
            }
            if (string.IsNullOrWhiteSpace(slotKey) || data == null)
            {
                return Task.FromResult(new CloudSaveOpResult(false, "Datos de guardado inválidos."));
            }

            _store[slotKey] = JsonUtility.ToJson(data);
            return Task.FromResult(new CloudSaveOpResult(true, "Guardado sincronizado (LocalMock)."));
        }

        public Task<CloudSaveLoadResult> DownloadSaveAsync(string slotKey, CancellationToken cancellationToken = default)
        {
            if (!_isAvailable)
            {
                return Task.FromResult(new CloudSaveLoadResult(false, false, null, string.IsNullOrEmpty(_unavailableReason) ? "Modo offline activo." : _unavailableReason));
            }
            if (string.IsNullOrWhiteSpace(slotKey) || !_store.TryGetValue(slotKey, out string json) || string.IsNullOrEmpty(json))
            {
                return Task.FromResult(new CloudSaveLoadResult(true, false, null, "Sin partida en la nube."));
            }

            try
            {
                PlayerSaveData parsed = JsonUtility.FromJson<PlayerSaveData>(json);
                return Task.FromResult(new CloudSaveLoadResult(true, parsed != null, parsed, "Descargado desde LocalMock."));
            }
            catch (Exception ex)
            {
                return Task.FromResult(new CloudSaveLoadResult(false, false, null, $"Error deserializando mock: {ex.Message}"));
            }
        }
    }
}
