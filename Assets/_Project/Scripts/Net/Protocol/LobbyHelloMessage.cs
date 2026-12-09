using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Cliente → host: quiere sentarse en la sala con este nombre (puede ser vacío), este ELO y este
    /// identificador anónimo (vacío si no lo envía o no es válido).
    /// </summary>
    public sealed class LobbyHelloMessage : NetMessage
    {
        public LobbyHelloMessage(string name, int rating = EloCalculator.InitialRating, string playerId = "")
        {
            Name = name ?? string.Empty;
            Rating = EloCalculator.Clamp(rating);
            PlayerId = PlayerIds.Sanitize(playerId);
        }

        public string Name { get; }

        /// <summary>ELO que declara el jugador (hasta que haya un backend que lo verifique, no es de fiar).</summary>
        public int Rating { get; }

        /// <summary>Identificador anónimo del jugador (32 caracteres hexadecimales) o vacío.</summary>
        public string PlayerId { get; }
    }
}
