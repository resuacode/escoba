using System;
using Escoba.Core;

namespace Escoba.App
{
    /// <summary>
    /// Perfil de ELO del jugador, guardado en el dispositivo: identificador anónimo, nivel y partidas puntuadas.
    /// Al empezar una partida puntuable se anota la penalización por abandono (<see cref="BeginMatch"/>); si la
    /// partida acaba con normalidad se sustituye por el resultado real (<see cref="CompleteMatch"/>), y si el
    /// jugador se va, cierra la aplicación o se cae el juego, la penalización se aplica al salir de la partida o,
    /// como tarde, en el siguiente arranque (<see cref="ApplyPending"/>). Mientras no haya backend, el nivel vive
    /// solo aquí y no es verificable.
    /// </summary>
    public sealed class RatingProfile
    {
        private readonly ISettingsStore _store;

        public RatingProfile(ISettingsStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Rating = EloCalculator.Clamp(_store.GetInt(SettingsKeys.Rating, EloCalculator.InitialRating));
            RatedMatches = Math.Max(0, _store.GetInt(SettingsKeys.RatedMatches, 0));
            HasPending = _store.GetInt(SettingsKeys.HasPendingPenalty, 0) == 1;
            PendingPenalty = Math.Min(0, _store.GetInt(SettingsKeys.PendingPenalty, 0));
            string id = _store.GetString(SettingsKeys.PlayerId, null);
            string secret = _store.GetString(SettingsKeys.PlayerSecret, null);
            if (!PlayerIds.IsValid(id) || string.IsNullOrEmpty(secret))
            {
                id = Guid.NewGuid().ToString("N");
                secret = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                _store.SetString(SettingsKeys.PlayerId, id);
                _store.SetString(SettingsKeys.PlayerSecret, secret);
                _store.Save();
            }

            PlayerId = id;
            Secret = secret;
        }

        /// <summary>
        /// Secreto del dispositivo: el backend lo asocia al identificador la primera vez que lo ve, así nadie más
        /// puede informar en nombre de este jugador. No se comparte con otros jugadores.
        /// </summary>
        public string Secret { get; }

        /// <summary>Fija el nivel con el que lo ha puntuado el backend (el nivel verificado manda sobre el local).</summary>
        public void SetRating(int rating)
        {
            int clamped = EloCalculator.Clamp(rating);
            if (clamped == Rating)
            {
                return;
            }

            Rating = clamped;
            _store.SetInt(SettingsKeys.Rating, Rating);
            _store.Save();
            Changed?.Invoke();
        }

        /// <summary>Se lanza al cambiar el nivel.</summary>
        public event Action Changed;

        /// <summary>Identificador anónimo y estable de este dispositivo (sin datos personales).</summary>
        public string PlayerId { get; }

        /// <summary>Nivel actual.</summary>
        public int Rating { get; private set; }

        /// <summary>Partidas puntuadas jugadas (terminadas o abandonadas).</summary>
        public int RatedMatches { get; private set; }

        /// <summary>Hay una partida puntuable sin cerrar cuya penalización se aplicará si no termina.</summary>
        public bool HasPending { get; private set; }

        /// <summary>Penalización (negativa o cero) que se aplicará si la partida pendiente no termina.</summary>
        public int PendingPenalty { get; private set; }

        /// <summary>Anota que empieza una partida puntuable y lo que costaría abandonarla.</summary>
        public void BeginMatch(int penaltyIfAbandoned)
        {
            HasPending = true;
            PendingPenalty = Math.Min(0, penaltyIfAbandoned);
            _store.SetInt(SettingsKeys.HasPendingPenalty, 1);
            _store.SetInt(SettingsKeys.PendingPenalty, PendingPenalty);
            _store.Save();
        }

        /// <summary>La partida terminó: aplica el cambio real y cierra la anotación pendiente.</summary>
        public RatingChange CompleteMatch(int delta)
        {
            ClearPending();
            return Apply(delta);
        }

        /// <summary>Aplica la penalización de una partida no terminada, si la hay. Devuelve null si no había.</summary>
        public RatingChange? ApplyPending()
        {
            if (!HasPending)
            {
                return null;
            }

            int penalty = PendingPenalty;
            ClearPending();
            return Apply(penalty);
        }

        /// <summary>Cierra la anotación pendiente sin cambiar el nivel (p. ej. se perdió la conexión).</summary>
        public void DiscardPending()
        {
            if (HasPending)
            {
                ClearPending();
                _store.Save();
            }
        }

        private void ClearPending()
        {
            HasPending = false;
            PendingPenalty = 0;
            _store.SetInt(SettingsKeys.HasPendingPenalty, 0);
            _store.SetInt(SettingsKeys.PendingPenalty, 0);
        }

        private RatingChange Apply(int delta)
        {
            int before = Rating;
            Rating = EloCalculator.Apply(Rating, delta);
            RatedMatches++;
            _store.SetInt(SettingsKeys.Rating, Rating);
            _store.SetInt(SettingsKeys.RatedMatches, RatedMatches);
            _store.Save();
            Changed?.Invoke();
            return new RatingChange(before, Rating);
        }
    }
}
