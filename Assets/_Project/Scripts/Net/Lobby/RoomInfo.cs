using System;

namespace Escoba.Net
{
    /// <summary>
    /// Datos públicos de una sala abierta: lo que ve quien busca partida en el listado de salas (quién la
    /// creó, de cuántos jugadores es, por parejas o individual, reglas y plazas ocupadas).
    /// </summary>
    public sealed class RoomInfo
    {
        public RoomInfo(string code, string hostName, int capacity, int players, bool teams, int presetIndex, bool quick = false)
        {
            Code = code ?? throw new ArgumentNullException(nameof(code));
            HostName = hostName ?? string.Empty;
            Capacity = capacity;
            Players = players;
            Teams = teams;
            PresetIndex = presetIndex;
            Quick = quick;
        }

        /// <summary>Código de la sala (el que se escribe para unirse).</summary>
        public string Code { get; }

        /// <summary>Nombre del anfitrión (vacío si no eligió).</summary>
        public string HostName { get; }

        /// <summary>Asientos de la partida (2 a 4).</summary>
        public int Capacity { get; }

        /// <summary>Jugadores humanos que hay ahora en la sala (incluido el anfitrión).</summary>
        public int Players { get; }

        /// <summary>Partida por parejas.</summary>
        public bool Teams { get; }

        /// <summary>Índice del preset de reglas.</summary>
        public int PresetIndex { get; }

        /// <summary>Sala creada por «Partida rápida»: solo la buscan los demás que pulsan ese botón y empieza sola al llegar el rival.</summary>
        public bool Quick { get; }

        /// <summary>Queda al menos una plaza libre.</summary>
        public bool HasFreeSeat => Players < Capacity;

        /// <summary>Copia con otro número de jugadores presentes.</summary>
        public RoomInfo WithPlayers(int players) => new RoomInfo(Code, HostName, Capacity, players, Teams, PresetIndex, Quick);
    }
}
