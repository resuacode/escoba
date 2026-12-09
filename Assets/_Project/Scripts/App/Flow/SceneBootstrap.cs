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
                StartCoroutine(RatingBackendClient.Register(
                    AppContext.Settings.RatingBackendUrl, AppContext.Rating.PlayerId, AppContext.Rating.Secret));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _identityRegistered = false;
        }
    }
}
