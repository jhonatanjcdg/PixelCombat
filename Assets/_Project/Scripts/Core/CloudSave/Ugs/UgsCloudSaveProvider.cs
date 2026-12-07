using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models;
using Unity.Services.Core;
using UnityEngine;

namespace PixelFrontier.Core.CloudSave
{
    /// <summary>
    /// Official Unity Gaming Services (Authentication + Cloud Save) provider.
    /// Auto-registers into <see cref="CloudSaveManager"/> at runtime while staying 100% silent and
    /// offline-safe whenever no Unity Cloud Project ID is linked or no internet connection exists.
    /// </summary>
    public sealed class UgsCloudSaveProvider : ICloudSaveProvider
    {
        public string ProviderName => "Unity Cloud Save";

        public bool IsAvailable
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Application.cloudProjectId)) return false;
                if (Application.internetReachability == NetworkReachability.NotReachable) return false;
                return true;
            }
        }

        public string UnavailableReason
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
                {
                    return "Sin Project ID vinculado (modo offline local activo).";
                }
                if (Application.internetReachability == NetworkReachability.NotReachable)
                {
                    return "Sin conexión a internet (guardado local activo).";
                }
                return string.Empty;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterRuntimeProvider()
        {
            CloudSaveManager.RegisterExternalProvider(new UgsCloudSaveProvider());
        }

        private static async Task<(bool Ready, string Error)> EnsureSignedInAsync()
        {
            if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
            {
                return (false, "Proyecto sin Unity Project ID vinculado.");
            }
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                return (false, "Sin conexión a internet.");
            }

            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                return (AuthenticationService.Instance.IsSignedIn, string.Empty);
            }
            catch (AuthenticationException ex)
            {
                return (false, $"Autenticación UGS no disponible ({ex.ErrorCode}).");
            }
            catch (RequestFailedException ex)
            {
                return (false, $"Servicios UGS no alcanzables ({ex.ErrorCode}).");
            }
            catch (Exception ex)
            {
                return (false, $"No se pudo inicializar UGS: {ex.Message}");
            }
        }

        public async Task<CloudSaveOpResult> UploadSaveAsync(string slotKey, PlayerSaveData data, CancellationToken cancellationToken = default)
        {
            if (!IsAvailable)
            {
                return new CloudSaveOpResult(false, UnavailableReason);
            }
            if (string.IsNullOrWhiteSpace(slotKey) || data == null)
            {
                return new CloudSaveOpResult(false, "Datos de guardado inválidos.");
            }

            var (ready, authErr) = await EnsureSignedInAsync();
            if (!ready)
            {
                return new CloudSaveOpResult(false, authErr);
            }

            try
            {
                string json = JsonUtility.ToJson(data);
                var payload = new Dictionary<string, object>
                {
                    { slotKey, json }
                };

                await CloudSaveService.Instance.Data.Player.SaveAsync(payload);
                return new CloudSaveOpResult(true, "Partida guardada en Unity Cloud Save.");
            }
            catch (CloudSaveException ex)
            {
                return new CloudSaveOpResult(false, $"Cloud Save error ({ex.Reason}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return new CloudSaveOpResult(false, $"Error al subir partida: {ex.Message}");
            }
        }

        public async Task<CloudSaveLoadResult> DownloadSaveAsync(string slotKey, CancellationToken cancellationToken = default)
        {
            if (!IsAvailable)
            {
                return new CloudSaveLoadResult(false, false, null, UnavailableReason);
            }
            if (string.IsNullOrWhiteSpace(slotKey))
            {
                return new CloudSaveLoadResult(false, false, null, "Clave de guardado inválida.");
            }

            var (ready, authErr) = await EnsureSignedInAsync();
            if (!ready)
            {
                return new CloudSaveLoadResult(false, false, null, authErr);
            }

            try
            {
                var keys = new HashSet<string> { slotKey };
                Dictionary<string, Item> items = await CloudSaveService.Instance.Data.Player.LoadAsync(keys);
                if (items == null || !items.TryGetValue(slotKey, out Item item) || item == null)
                {
                    return new CloudSaveLoadResult(true, false, null, "Sin partida previa en la nube.");
                }

                string json = item.Value.GetAsString();
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new CloudSaveLoadResult(true, false, null, "Registro en la nube vacío.");
                }

                PlayerSaveData parsed = JsonUtility.FromJson<PlayerSaveData>(json);
                return new CloudSaveLoadResult(true, parsed != null, parsed, "Partida descargada desde Unity Cloud Save.");
            }
            catch (CloudSaveException ex)
            {
                return new CloudSaveLoadResult(false, false, null, $"Cloud Save error ({ex.Reason}): {ex.Message}");
            }
            catch (Exception ex)
            {
                return new CloudSaveLoadResult(false, false, null, $"Error al descargar partida: {ex.Message}");
            }
        }
    }
}
