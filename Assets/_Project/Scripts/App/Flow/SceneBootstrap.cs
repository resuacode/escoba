using System.Collections;
using System.Linq;
using UnityEngine;

namespace Escoba.App
{
    /// <summary>
    /// Presente en cada escena: inicializa <see cref="AppContext"/> antes que cualquier otro script,
    /// para que cada escena pueda arrancarse directamente desde el editor.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SceneBootstrap : MonoBehaviour
    {
        // Una vez por sesión: basta con registrar el identificador en la primera escena.
        private static bool _identityRegistered;

        [SerializeField] private GameSettings _settings;

        private void Awake()
        {
            AppContext.EnsureInitialized(_settings);
            // En modo batch (CI, tests por línea de comandos) no se registra: llenaría la base de identificadores de prueba.
            if (!_identityRegistered && !Application.isBatchMode && AppContext.Rating != null && !string.IsNullOrEmpty(AppContext.Settings.RatingBackendUrl))
            {
                _identityRegistered = true;
                StartCoroutine(RegisterAndSync());
            }
        }

        /// <summary>Registra el identificador y adopta el nivel verificado del backend (manda sobre el local).</summary>
        private static IEnumerator RegisterAndSync()
        {
            string url = AppContext.Settings.RatingBackendUrl;
            yield return RatingBackendClient.Register(url, AppContext.Rating.PlayerId, AppContext.Rating.Secret);
            yield return RatingBackendClient.FetchBans(url, hashes => AppContext.Bans?.Replace(hashes));
            yield return RatingBackendClient.FetchRatings(url, new[] { AppContext.Rating.PlayerId }, entries =>
            {
                BackendRatingEntry mine = entries?.FirstOrDefault(e => e.id == AppContext.Rating.PlayerId);
                if (mine != null && !AppContext.Rating.HasPending)
                {
                    AppContext.Rating.SetRating(mine.rating);
                }
            });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _identityRegistered = false;
        }
    }
}
