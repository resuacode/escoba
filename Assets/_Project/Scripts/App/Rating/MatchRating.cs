using System;
using System.Collections.Generic;
using System.Linq;
using Escoba.Core;

namespace Escoba.App
{
    /// <summary>
    /// ELO de una partida online concreta desde el punto de vista de este dispositivo: construye los asientos
    /// puntuables con los niveles declarados en la sala, anota la penalización por abandono al empezar y
    /// calcula el cambio real al terminar. Sin lógica de Unity: la usa <c>GameController</c>.
    /// </summary>
    public sealed class MatchRating
    {
        private readonly RatingProfile _profile;
        private readonly IReadOnlyList<SeatType> _seats;
        private readonly IReadOnlyList<int> _ratings;
        private readonly bool _teams;
        private readonly int _localSeat;
        private bool _begun;
        private bool _settled;

        /// <param name="seats">Tipo de cada asiento (los bots no puntúan).</param>
        /// <param name="ratings">ELO declarado por asiento.</param>
        public MatchRating(RatingProfile profile, IReadOnlyList<SeatType> seats, IReadOnlyList<int> ratings, bool teams, int localSeat)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _seats = seats ?? throw new ArgumentNullException(nameof(seats));
            _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
            _teams = teams;
            _localSeat = localSeat;
            IsRated = EloCalculator.IsRated(Players(null));
        }

        /// <summary>La partida puntúa (hay al menos dos bandos con humanos).</summary>
        public bool IsRated { get; }

        /// <summary>Ya se ha aplicado el resultado (o la penalización) de esta partida.</summary>
        public bool IsSettled => _settled;

        /// <summary>Anota la penalización por abandono antes de repartir. No hace nada si la partida no puntúa.</summary>
        public void Begin()
        {
            if (!IsRated || _begun)
            {
                return;
            }

            _begun = true;
            int[] deltas = EloCalculator.ComputeDeltas(Players(new[] { _localSeat }), ZeroScores());
            _profile.BeginMatch(deltas[_localSeat]);
        }

        /// <summary>
        /// La partida termina (o se interrumpe porque otros se van). <paramref name="sideScores"/> son las
        /// puntuaciones por bando y <paramref name="abandonedSeats"/> los humanos que se fueron. Devuelve el cambio
        /// de este jugador, o null si la partida no puntúa o ya estaba resuelta.
        /// </summary>
        public RatingChange? Finish(IReadOnlyList<int> sideScores, IEnumerable<int> abandonedSeats)
        {
            if (!IsRated || !_begun || _settled)
            {
                return null;
            }

            _settled = true;
            int[] deltas = EloCalculator.ComputeDeltas(Players(abandonedSeats), sideScores);
            UpdatedRatings = Enumerable.Range(0, _seats.Count)
                .Select(s => EloCalculator.Apply(s < _ratings.Count ? _ratings[s] : EloCalculator.InitialRating, deltas[s]))
                .ToArray();
            return _profile.CompleteMatch(deltas[_localSeat]);
        }

        /// <summary>
        /// Niveles de todos los asientos tras el resultado (para la revancha, donde ya no se vuelven a intercambiar).
        /// Los asientos de bots conservan el nivel inicial. Es el nivel declarado, no verificado.
        /// </summary>
        public IReadOnlyList<int> UpdatedRatings { get; private set; }

        /// <summary>
        /// Este jugador se va antes de que acabe (menú, expulsión por inactividad): se aplica la penalización.
        /// Null si no había nada pendiente.
        /// </summary>
        public RatingChange? Abandon()
        {
            if (!_begun || _settled)
            {
                return null;
            }

            _settled = true;
            return _profile.ApplyPending();
        }

        /// <summary>La partida se cierra sin consecuencias (se perdió la conexión): no cambia el nivel.</summary>
        public void Cancel()
        {
            if (_begun && !_settled)
            {
                _settled = true;
                _profile.DiscardPending();
            }
        }

        private int[] ZeroScores() => new int[_teams ? 2 : _seats.Count];

        private IReadOnlyList<RatedPlayer> Players(IEnumerable<int> abandoned)
        {
            var gone = new HashSet<int>(abandoned ?? Enumerable.Empty<int>());
            var players = new List<RatedPlayer>(_seats.Count);
            for (int seat = 0; seat < _seats.Count; seat++)
            {
                int side = _teams ? seat % 2 : seat;
                int rating = seat < _ratings.Count ? _ratings[seat] : EloCalculator.InitialRating;
                players.Add(new RatedPlayer(side, rating, _seats[seat] != SeatType.Bot, gone.Contains(seat)));
            }

            return players;
        }
    }
}
