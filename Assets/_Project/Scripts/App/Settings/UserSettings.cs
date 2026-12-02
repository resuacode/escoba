using System;
using System.Globalization;

namespace Escoba.App
{
    /// <summary>
    /// Ajustes del jugador (idioma, volúmenes, velocidad de animación, accesibilidad). Los valores por defecto
    /// solo se usan mientras el jugador no cambie nada: cada cambio se guarda al momento en el
    /// <see cref="ISettingsStore"/> y se recupera en la siguiente sesión.
    /// </summary>
    public sealed class UserSettings
    {
        /// <summary>Idioma por defecto (gallego).</summary>
        public const string DefaultLanguage = "gl";

        /// <summary>Volumen de música por defecto (0-1).</summary>
        public const float DefaultMusicVolume = 0.5f;

        /// <summary>Volumen de efectos por defecto (0-1).</summary>
        public const float DefaultSfxVolume = 0.8f;

        /// <summary>Idiomas en el orden en que se ofrecen en Ajustes.</summary>
        public static readonly string[] LanguageOrder = { "gl", "es", "en" };

        private readonly ISettingsStore _store;

        /// <param name="largeUiDefault">Valor por defecto de la interfaz grande (en móvil, activada).</param>
        public UserSettings(ISettingsStore store, bool largeUiDefault = false)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Language = _store.GetString(SettingsKeys.Language, DefaultLanguage);
            MusicVolume = ReadVolume(SettingsKeys.MusicVolume, DefaultMusicVolume);
            SfxVolume = ReadVolume(SettingsKeys.SfxVolume, DefaultSfxVolume);
            int speed = _store.GetInt(SettingsKeys.AnimationSpeed, (int)AnimationSpeedLevel.Normal);
            Speed = Enum.IsDefined(typeof(AnimationSpeedLevel), speed) ? (AnimationSpeedLevel)speed : AnimationSpeedLevel.Normal;
            HighContrast = _store.GetInt(SettingsKeys.HighContrast, 0) == 1;
            LargeUi = _store.GetInt(SettingsKeys.LargeUi, largeUiDefault ? 1 : 0) == 1;
            HideOtherNames = _store.GetInt(SettingsKeys.HideOtherNames, 0) == 1;
        }

        /// <summary>Se lanza tras cambiar cualquier ajuste.</summary>
        public event Action Changed;

        /// <summary>Código del idioma elegido.</summary>
        public string Language { get; private set; }

        /// <summary>Volumen de la música (0-1).</summary>
        public float MusicVolume { get; private set; }

        /// <summary>Volumen de los efectos (0-1).</summary>
        public float SfxVolume { get; private set; }

        /// <summary>Velocidad de las animaciones.</summary>
        public AnimationSpeedLevel Speed { get; private set; }

        /// <summary>Alto contraste: resaltados que no dependen solo del color (daltonismo).</summary>
        public bool HighContrast { get; private set; }

        /// <summary>Interfaz grande: textos y botones de jugada más grandes.</summary>
        public bool LargeUi { get; private set; }

        /// <summary>Muestra «Jugador N» en vez del nombre elegido por los demás jugadores online.</summary>
        public bool HideOtherNames { get; private set; }

        /// <summary>Multiplicador de velocidad de animaciones y esperas.</summary>
        public float SpeedMultiplier => SpeedMultiplierOf(Speed);

        /// <summary>Multiplicador de una velocidad (lenta 0,7×, normal 1×, rápida 1,6×).</summary>
        public static float SpeedMultiplierOf(AnimationSpeedLevel speed)
        {
            switch (speed)
            {
                case AnimationSpeedLevel.Slow:
                    return 0.7f;
                case AnimationSpeedLevel.Fast:
                    return 1.6f;
                default:
                    return 1f;
            }
        }

        /// <summary>Cambia el idioma.</summary>
        public void SetLanguage(string language)
        {
            if (string.IsNullOrEmpty(language) || language == Language)
            {
                return;
            }

            Language = language;
            _store.SetString(SettingsKeys.Language, language);
            Commit();
        }

        /// <summary>Cambia el volumen de la música (se limita a 0-1).</summary>
        public void SetMusicVolume(float volume)
        {
            volume = Clamp01(volume);
            if (Math.Abs(volume - MusicVolume) < 0.0001f)
            {
                return;
            }

            MusicVolume = volume;
            _store.SetString(SettingsKeys.MusicVolume, Format(volume));
            Commit();
        }

        /// <summary>Cambia el volumen de los efectos (se limita a 0-1).</summary>
        public void SetSfxVolume(float volume)
        {
            volume = Clamp01(volume);
            if (Math.Abs(volume - SfxVolume) < 0.0001f)
            {
                return;
            }

            SfxVolume = volume;
            _store.SetString(SettingsKeys.SfxVolume, Format(volume));
            Commit();
        }

        /// <summary>Cambia la velocidad de las animaciones.</summary>
        public void SetSpeed(AnimationSpeedLevel speed)
        {
            if (speed == Speed || !Enum.IsDefined(typeof(AnimationSpeedLevel), speed))
            {
                return;
            }

            Speed = speed;
            _store.SetInt(SettingsKeys.AnimationSpeed, (int)speed);
            Commit();
        }

        /// <summary>Activa o desactiva el alto contraste.</summary>
        public void SetHighContrast(bool enabled)
        {
            if (enabled == HighContrast)
            {
                return;
            }

            HighContrast = enabled;
            _store.SetInt(SettingsKeys.HighContrast, enabled ? 1 : 0);
            Commit();
        }

        /// <summary>Activa o desactiva la interfaz grande.</summary>
        public void SetLargeUi(bool enabled)
        {
            if (enabled == LargeUi)
            {
                return;
            }

            LargeUi = enabled;
            _store.SetInt(SettingsKeys.LargeUi, enabled ? 1 : 0);
            Commit();
        }

        /// <summary>Activa o desactiva ocultar los nombres de los demás jugadores online.</summary>
        public void SetHideOtherNames(bool enabled)
        {
            if (enabled == HideOtherNames)
            {
                return;
            }

            HideOtherNames = enabled;
            _store.SetInt(SettingsKeys.HideOtherNames, enabled ? 1 : 0);
            Commit();
        }

        private void Commit()
        {
            _store.Save();
            Changed?.Invoke();
        }

        // Los volúmenes se guardan como texto invariante: ISettingsStore no tiene floats.
        private float ReadVolume(string key, float defaultValue)
        {
            string raw = _store.GetString(key, null);
            return raw != null && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                ? Clamp01(value)
                : defaultValue;
        }

        private static string Format(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static float Clamp01(float value) => float.IsNaN(value) ? 0f : Math.Max(0f, Math.Min(1f, value));
    }
}
