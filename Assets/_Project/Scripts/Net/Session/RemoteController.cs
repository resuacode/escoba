using System;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Controlador de un asiento ocupado por un jugador remoto. El bucle de partida del host lo
    /// trata como cualquier otro: le pide una jugada y espera. La respuesta llega cuando
    /// <see cref="HostSession"/> recibe y valida el comando de ese jugador. Si el jugador abandona,
    /// <see cref="SetFallback"/> lo sustituye por otro controlador (p. ej. un bot Medio).
    /// </summary>
    public sealed class RemoteController : IPlayerController
    {
        private readonly Func<PlayCardCommand, bool> _isStillValid;
        private Action<PlayCardCommand> _pending;
        private PlayerView _pendingView;
        private PlayCardCommand _early;
        private IPlayerController _fallback;

        internal RemoteController(int seat, Func<PlayCardCommand, bool> isStillValid)
        {
            Seat = seat;
            _isStillValid = isStillValid;
        }

        /// <summary>Asiento que controla.</summary>
        public int Seat { get; }

        /// <summary>Indica si el asiento ya lo juega un sustituto.</summary>
        public bool HasFallback => _fallback != null;

        /// <summary>Indica si hay una jugada pendiente de este jugador.</summary>
        public bool IsWaiting => _pending != null;

        /// <inheritdoc />
        public bool IsLocalHuman => false;

        /// <inheritdoc />
        public void RequestCommand(PlayerView view, Action<PlayCardCommand> submit)
        {
            if (submit == null)
            {
                throw new ArgumentNullException(nameof(submit));
            }

            if (_fallback != null)
            {
                _fallback.RequestCommand(view, submit);
                return;
            }

            // El jugador remoto puede haberse adelantado: su cliente recibe los eventos antes de que
            // el host termine de animar. Se usa su jugada si sigue siendo válida.
            PlayCardCommand early = _early;
            _early = null;
            if (early != null && _isStillValid(early))
            {
                submit(early);
                return;
            }

            _pending = submit;
            _pendingView = view;
        }

        /// <inheritdoc />
        public void CancelRequest()
        {
            _pending = null;
            _pendingView = null;
            _early = null;
            _fallback?.CancelRequest();
        }

        /// <summary>Sustituye al jugador (abandono). Si había una jugada pendiente, la responde el sustituto.</summary>
        public void SetFallback(IPlayerController fallback)
        {
            _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
            if (_pending != null)
            {
                Action<PlayCardCommand> submit = _pending;
                PlayerView view = _pendingView;
                _pending = null;
                _pendingView = null;
                fallback.RequestCommand(view, submit);
            }
        }

        /// <summary>
        /// Entrega la jugada recibida por red (ya validada por el motor). Si el host aún no la ha
        /// pedido, la guarda para el siguiente <see cref="RequestCommand"/>.
        /// </summary>
        internal void Deliver(PlayCardCommand command)
        {
            if (_fallback != null)
            {
                return; // El asiento ya lo juega un sustituto.
            }

            if (_pending == null)
            {
                _early = command;
                return;
            }

            Action<PlayCardCommand> submit = _pending;
            _pending = null;
            _pendingView = null;
            submit(command);
        }
    }
}
