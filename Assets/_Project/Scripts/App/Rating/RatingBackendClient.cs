using System;
using System.Collections;
using System.Linq;
using System.Text;
using Escoba.Net;
using UnityEngine;
using UnityEngine.Networking;

namespace Escoba.App
{
    /// <summary>Respuesta del backend a un informe de partida (formato en <c>backend/src/index.js</c>).</summary>
    [Serializable]
    public sealed class BackendReportResponse
    {
        public string status;
        public BackendReportResult result;
        public string error;
    }

    [Serializable]
    public sealed class BackendReportResult
    {
        public BackendPlayerOutcome[] players;
    }

    [Serializable]
    public sealed class BackendPlayerOutcome
    {
        public string playerId;
        public int delta;
        public int rating;
    }

    /// <summary>
    /// Cliente HTTP del backend de ranking (Cloudflare Worker). Si no hay URL configurada en
    /// <see cref="GameSettings"/>, no hace nada y el ELO queda solo en el dispositivo. Usa corrutinas de
    /// <c>UnityWebRequest</c>, que también funcionan en WebGL.
    /// </summary>
    public static class RatingBackendClient
    {
        /// <summary>Segundos entre reintentos mientras faltan los informes de otros jugadores.</summary>
        public const float RetrySeconds = 4f;

        /// <summary>Reintentos máximos mientras el backend responde «pendiente».</summary>
        public const int MaxRetries = 8;

        /// <summary>Interpreta la respuesta JSON del backend; null si no es válida.</summary>
        public static BackendReportResponse ParseResponse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<BackendReportResponse>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Nivel que el backend ha asignado a un jugador tras la partida (null si no aparece).</summary>
        public static int? RatingOf(BackendReportResponse response, string playerId)
        {
            BackendPlayerOutcome outcome = response?.result?.players?.FirstOrDefault(p => p.playerId == playerId);
            return outcome?.rating;
        }

        /// <summary>
        /// Registra el identificador del dispositivo con su secreto. Se llama al arrancar, antes de que el
        /// identificador se comparta en ninguna sala, para que nadie pueda reclamarlo antes que su dueño.
        /// Es idempotente. Sin URL o sin conexión no hace nada.
        /// </summary>
        public static IEnumerator Register(string baseUrl, string playerId, string secret)
        {
            if (string.IsNullOrEmpty(baseUrl))
            {
                yield break;
            }

            byte[] body = Encoding.UTF8.GetBytes("{\"playerId\":\"" + playerId + "\"}");
            using (var request = new UnityWebRequest(baseUrl.TrimEnd('/') + "/v1/players/register", UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("X-Player-Secret", secret);
                request.timeout = 15;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Escoba] No se pudo registrar el identificador en el backend de ranking: {request.error}");
                }
            }
        }

        /// <summary>
        /// Envía el informe y, si otros jugadores aún no han enviado el suyo, lo repite hasta que la partida se
        /// cierre. <paramref name="done"/> recibe la última respuesta (null si no hubo conexión).
        /// </summary>
        public static IEnumerator Report(string baseUrl, string secret, MatchReport report, Action<BackendReportResponse> done)
        {
            if (string.IsNullOrEmpty(baseUrl))
            {
                done?.Invoke(null);
                yield break;
            }

            byte[] body = Encoding.UTF8.GetBytes(report.ToJson());
            BackendReportResponse last = null;
            for (int attempt = 0; attempt <= MaxRetries; attempt++)
            {
                using (var request = new UnityWebRequest(baseUrl.TrimEnd('/') + "/v1/matches/report", UnityWebRequest.kHttpVerbPOST))
                {
                    request.uploadHandler = new UploadHandlerRaw(body);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("X-Player-Secret", secret);
                    request.timeout = 15;
                    yield return request.SendWebRequest();

                    // Se interpreta aunque el código HTTP sea de error: el backend explica el motivo en el cuerpo.
                    BackendReportResponse response = ParseResponse(request.downloadHandler?.text);
                    if (response == null)
                    {
                        break; // Sin conexión o respuesta ilegible: no se reintenta.
                    }

                    last = response;
                    if (response.status != "pending" && response.status != "finalizing")
                    {
                        break;
                    }
                }

                yield return new WaitForSecondsRealtime(RetrySeconds);
            }

            done?.Invoke(last);
        }
    }
}
