using System.Collections.Generic;
using System.Linq;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Datos con los que arranca la partida online, iguales para todos: tamaño de la sala, parejas,
    /// reglas y quién ocupa cada asiento. Cada jugador recibe además su propio asiento.
    /// </summary>
    public sealed class LobbyStartInfo
    {
        public LobbyStartInfo(int capacity, bool teams, int presetIndex, int localSeat,
            IReadOnlyList<bool> isHuman, IReadOnlyList<string> names, IReadOnlyDictionary<int, int> remoteSeats,
            IReadOnlyList<int> ratings = null, IReadOnlyList<string> playerIds = null)
        {
            PlayerIds = playerIds ?? Enumerable.Repeat(string.Empty, capacity).ToArray();
            Ratings = ratings ?? Enumerable.Repeat(EloCalculator.InitialRating, capacity).ToArray();
            Capacity = capacity;
            Teams = teams;
            PresetIndex = presetIndex;
            LocalSeat = localSeat;
            IsHuman = isHuman;
            Names = names;
            RemoteSeats = remoteSeats;
        }

        /// <summary>Número de asientos.</summary>
        public int Capacity { get; }

        /// <summary>Partida por parejas (solo con 4).</summary>
        public bool Teams { get; }

        /// <summary>Índice del preset de reglas.</summary>
        public int PresetIndex { get; }

        /// <summary>Asiento de este dispositivo.</summary>
        public int LocalSeat { get; }

        /// <summary>Por asiento: true si lo ocupa un humano (en otro caso, un bot del host).</summary>
        public IReadOnlyList<bool> IsHuman { get; }

        /// <summary>Por asiento: nombre elegido por el jugador, o null si no eligió ninguno.</summary>
        public IReadOnlyList<string> Names { get; }

        /// <summary>Por asiento: ELO declarado por el jugador (el inicial en los bots).</summary>
        public IReadOnlyList<int> Ratings { get; }

        /// <summary>Por asiento: identificador anónimo del jugador (vacío en bots o si no lo envió).</summary>
        public IReadOnlyList<string> PlayerIds { get; }

        /// <summary>Solo en el host: asiento (valor) de cada par remoto (clave). En un cliente, vacío.</summary>
        public IReadOnlyDictionary<int, int> RemoteSeats { get; }
    }
}
