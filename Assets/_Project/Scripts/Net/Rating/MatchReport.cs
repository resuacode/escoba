using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Escoba.Net
{
    /// <summary>
    /// Informe del resultado de una partida online que cada humano envía al backend de ranking. El backend
    /// puntúa la partida cuando los informes de todos los humanos que siguen en ella coinciden, así que dos
    /// dispositivos honestos deben producir el mismo contenido. <see cref="MatchId"/> es el compromiso de
    /// semilla del host (igual para todos). Formato en <c>backend/src/report.js</c>.
    /// </summary>
    public sealed class MatchReport
    {
        public MatchReport(string matchId, string reporter, bool teams, IReadOnlyList<ReportParticipant> participants,
            IReadOnlyList<int> scores, IReadOnlyList<int> abandoned)
        {
            MatchId = matchId ?? throw new ArgumentNullException(nameof(matchId));
            Reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
            Teams = teams;
            Participants = participants ?? throw new ArgumentNullException(nameof(participants));
            Scores = scores ?? throw new ArgumentNullException(nameof(scores));
            Abandoned = abandoned ?? throw new ArgumentNullException(nameof(abandoned));
        }

        /// <summary>Hash del compromiso de semilla, en 64 caracteres hexadecimales.</summary>
        public string MatchId { get; }

        /// <summary>Identificador anónimo de quien informa.</summary>
        public string Reporter { get; }

        public bool Teams { get; }

        /// <summary>Participantes por orden de asiento.</summary>
        public IReadOnlyList<ReportParticipant> Participants { get; }

        /// <summary>Puntuación final por bando.</summary>
        public IReadOnlyList<int> Scores { get; }

        /// <summary>Asientos de humanos que se fueron antes del final.</summary>
        public IReadOnlyList<int> Abandoned { get; }

        /// <summary>Hexadecimal en minúsculas de unos bytes (para el identificador de partida).</summary>
        public static string Hex(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
            {
                text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>El informe en JSON, listo para enviarlo al backend.</summary>
        public string ToJson()
        {
            var json = new StringBuilder();
            json.Append("{\"matchId\":\"").Append(MatchId).Append("\",\"reporter\":\"").Append(Reporter).Append("\",");
            json.Append("\"teams\":").Append(Teams ? "true" : "false").Append(",\"participants\":[");
            for (int i = 0; i < Participants.Count; i++)
            {
                ReportParticipant p = Participants[i];
                json.Append(i > 0 ? "," : string.Empty);
                json.Append("{\"seat\":").Append(i.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"playerId\":\"").Append(p.PlayerId).Append("\",\"human\":").Append(p.IsHuman ? "true" : "false").Append('}');
            }

            json.Append("],\"scores\":[").Append(string.Join(",", Join(Scores))).Append("],\"abandoned\":[");
            json.Append(string.Join(",", Join(Abandoned))).Append("]}");
            return json.ToString();
        }

        private static IEnumerable<string> Join(IReadOnlyList<int> values)
        {
            foreach (int value in values)
            {
                yield return value.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>Un asiento del informe: su identificador anónimo (vacío en bots) y si es humano.</summary>
    public readonly struct ReportParticipant
    {
        public ReportParticipant(string playerId, bool isHuman)
        {
            PlayerId = playerId ?? string.Empty;
            IsHuman = isHuman;
        }

        public string PlayerId { get; }

        public bool IsHuman { get; }
    }
}
