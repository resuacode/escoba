using System;
using UnityEngine;

namespace Escoba.Presentation
{
    /// <summary>
    /// Vigila el tamaño de la pantalla y decide si la interfaz va en horizontal o en vertical
    /// (<see cref="UiOrientationRules"/>). Al cambiar aplica todos los <see cref="OrientationLayout"/>
    /// del Canvas y avisa con <see cref="Changed"/> en el mismo fotograma. Va en el Canvas de cada
    /// escena; las referencias se inyectan desde <c>SceneBuilder</c> (no es un singleton).
    /// Se ejecuta antes que el resto para que escalado y maquetación usen ya la orientación nueva.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class ScreenOrientationWatcher : MonoBehaviour
    {
        [Tooltip("Si es falso, la escena aún no tiene diseño vertical y se queda siempre en horizontal.")]
        [SerializeField] private bool _portraitSupported;

        private OrientationLayout[] _layouts = Array.Empty<OrientationLayout>();
        private UiOrientation _current;
        private bool _initialized;
        private UiOrientation? _forced;

        /// <summary>Se lanza tras aplicar las maquetaciones de la orientación nueva.</summary>
        public event Action<UiOrientation> Changed;

        /// <summary>Orientación actual de la interfaz.</summary>
        public UiOrientation Current
        {
            get
            {
                EnsureInitialized();
                return _current;
            }
        }

        /// <summary>Si la escena tiene diseño vertical.</summary>
        public bool PortraitSupported => _portraitSupported;

        /// <summary>
        /// Fija la orientación sin mirar la pantalla (pruebas y QA); <c>null</c> vuelve a seguir la
        /// pantalla. Se aplica al momento aunque la escena no tenga diseño vertical.
        /// </summary>
        public void ForceOrientation(UiOrientation? orientation)
        {
            EnsureInitialized();
            _forced = orientation;
            SetOrientation(Evaluate());
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            // Las escenas se guardan con la colocación horizontal: si empezamos en vertical, se
            // recolocan aquí, después de los Awake del resto de componentes.
            if (_current == UiOrientation.Portrait)
            {
                ApplyLayouts();
            }
        }

        private void Update()
        {
            SetOrientation(Evaluate());
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _layouts = GetComponentsInChildren<OrientationLayout>(true);
            _current = (_portraitSupported
                ? UiOrientationRules.Initial(Screen.width, Screen.height)
                : UiOrientation.Landscape);
        }

        private UiOrientation Evaluate()
        {
            if (_forced.HasValue)
            {
                return _forced.Value;
            }

            return _portraitSupported
                ? UiOrientationRules.FromSize(Screen.width, Screen.height, _current)
                : UiOrientation.Landscape;
        }

        private void SetOrientation(UiOrientation orientation)
        {
            if (orientation == _current)
            {
                return;
            }

            _current = orientation;
            ApplyLayouts();
            Changed?.Invoke(_current);
        }

        private void ApplyLayouts()
        {
            foreach (OrientationLayout layout in _layouts)
            {
                if (layout != null)
                {
                    layout.Apply(_current);
                }
            }
        }
    }
}
