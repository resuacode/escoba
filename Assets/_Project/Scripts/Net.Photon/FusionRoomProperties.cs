using System;
using System.Collections.Generic;
using Escoba.Core;
using Fusion;

namespace Escoba.Net.Photon
{
    /// <summary>
    /// Traduce los datos públicos de una sala (<see cref="RoomInfo"/>) a las propiedades de sesión de
    /// Photon, que viajan en el listado de salas, y viceversa.
    /// </summary>
    public static class FusionRoomProperties
    {
        private const string CapacityKey = "n";
        private const string TeamsKey = "t";
        private const string PresetKey = "p";
        private const string HostKey = "h";
        private const string QuickKey = "q";

        /// <summary>Propiedades de sesión con los datos de la sala (la sesión las fija al crearse).</summary>
        public static Dictionary<string, SessionProperty> ToProperties(RoomInfo room)
        {
            if (room == null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            return new Dictionary<string, SessionProperty>
            {
                [CapacityKey] = room.Capacity,
                [TeamsKey] = room.Teams ? 1 : 0,
                [PresetKey] = room.PresetIndex,
                [HostKey] = room.HostName ?? string.Empty,
                [QuickKey] = room.Quick ? 1 : 0,
            };
        }

        /// <summary>
        /// Interpreta una sesión del listado. Devuelve null si no es una sala de Escoba abierta y visible
        /// (otra aplicación, sesión de pruebas, cerrada o sin los datos esperados).
        /// </summary>
        public static RoomInfo TryParse(SessionInfo session)
        {
            if (session == null || !session.IsValid || !session.IsOpen || !session.IsVisible)
            {
                return null;
            }

            string code = RoomCode.FromSessionName(session.Name);
            if (code == null || session.Properties == null)
            {
                return null;
            }

            if (!TryInt(session, CapacityKey, out int capacity) || !TryInt(session, TeamsKey, out int teams)
                || !TryInt(session, PresetKey, out int preset) || capacity < 2 || capacity > 4)
            {
                return null;
            }

            string host = string.Empty;
            if (session.Properties.TryGetValue(HostKey, out SessionProperty property) && property.PropertyValue is string text)
            {
                host = PlayerNameRules.Sanitize(text) ?? string.Empty; // Viene de red: se limpia y filtra.
            }

            bool quick = TryInt(session, QuickKey, out int quickValue) && quickValue != 0;
            return new RoomInfo(code, host, capacity, session.PlayerCount, teams != 0, preset, quick);
        }

        private static bool TryInt(SessionInfo session, string key, out int value)
        {
            value = 0;
            if (!session.Properties.TryGetValue(key, out SessionProperty property) || property == null || property.PropertyValue == null)
            {
                return false;
            }

            try
            {
                value = Convert.ToInt32(property.PropertyValue);
                return true;
            }
            catch (Exception e) when (e is FormatException || e is InvalidCastException || e is OverflowException)
            {
                return false;
            }
        }
    }
}
