using System;
using System.Collections.Generic;
using Escoba.AI;
using Escoba.Core;
using Escoba.Net;

namespace Escoba.Tests.EditMode
{
    /// <summary>
    /// Partida online completa en memoria: el host (asiento 0) ejecuta el motor y juega con un bot;
    /// los demás asientos son clientes con su propio bot. Reproduce el bucle de GameController sin
    /// Unity: pide jugada al asiento, la aplica y publica los eventos filtrados.
    /// </summary>
    internal sealed class OnlineMatchHarness
    {
        public const int HostPeer = 0;

        private readonly IPlayerController[] _controllers;

        public OnlineMatchHarness(RulesConfig rules, ulong seed, Func<int, IBotStrategy> botOf = null)
        {
            botOf = botOf ?? (_ => new EasyBot());
            Network = new LocalNetwork();
            INetworkTransport hostTransport = Network.CreatePeer();
            Engine = new GameEngine(rules, seed);
            Host = new HostSession(Engine, hostTransport);
            _controllers = new IPlayerController[rules.PlayerCount];
            Clients = new ClientSession[rules.PlayerCount];
            Transports = new INetworkTransport[rules.PlayerCount];
            ReceivedByClient = new List<GameEvent>[rules.PlayerCount];
            Views = new List<PlayerView>[rules.PlayerCount];
            _controllers[0] = new AIController(botOf(0), new Pcg32Random(BotSeed(seed, 0)));
            for (int seat = 1; seat < rules.PlayerCount; seat++)
            {
                int s = seat;
                INetworkTransport transport = Network.CreatePeer();
                Transports[s] = transport;
                var client = new ClientSession(transport, HostPeer);
                var bot = new AIController(botOf(s), new Pcg32Random(BotSeed(seed, s)));
                ReceivedByClient[s] = new List<GameEvent>();
                Views[s] = new List<PlayerView>();
                client.UpdateReceived += (events, view) =>
                {
                    ReceivedByClient[s].AddRange(events);
                    Views[s].Add(view);
                    if (view.IsMyTurn && AutoPlay)
                    {
                        bot.RequestCommand(view, client.SendCommand);
                    }
                };
                Clients[s] = client;
                _controllers[s] = Host.AddRemote(transport.LocalPeerId, s);
            }
        }

        public LocalNetwork Network { get; }

        /// <summary>Jugadas aplicadas por el host, en orden (para la auditoría).</summary>
        public List<IGameCommand> Applied { get; } = new List<IGameCommand>();

        public GameEngine Engine { get; }

        public HostSession Host { get; }

        public ClientSession[] Clients { get; }

        /// <summary>Transporte de cada cliente (para enviar bytes a mano en los tests).</summary>
        public INetworkTransport[] Transports { get; }

        public List<GameEvent>[] ReceivedByClient { get; }

        public List<PlayerView>[] Views { get; }

        /// <summary>Los clientes juegan solos con su bot cuando les toca.</summary>
        public bool AutoPlay { get; set; } = true;

        /// <summary>Número máximo de bytes de un mensaje enviado por la red.</summary>
        public int MaxMessageBytes => Network.MaxMessageBytes;

        public IPlayerController ControllerOf(int seat) => _controllers[seat];

        public static ulong BotSeed(ulong seed, int seat) => seed * 31UL + (ulong)seat + 1UL;

        /// <summary>Arranca la partida y publica el reparto.</summary>
        public void Start()
        {
            Host.Publish(Engine.StartGame());
            Network.DeliverAll();
        }

        /// <summary>Un paso del bucle del host: pide y aplica una jugada, o pasa de ronda.</summary>
        public void Step()
        {
            GameState state = Engine.State;
            if (state.Phase == GamePhase.RoundOver)
            {
                var next = new StartNextRoundCommand(0);
                Applied.Add(next);
                Host.Publish(Engine.Apply(next));
                Network.DeliverAll();
                return;
            }

            int seat = state.CurrentSeat;
            PlayCardCommand command = null;
            _controllers[seat].RequestCommand(Engine.GetView(seat), c => command = c);
            for (int guard = 0; command == null && guard < 5; guard++)
            {
                Network.DeliverAll();
            }

            if (command == null)
            {
                throw new InvalidOperationException("El asiento " + seat + " no ha respondido.");
            }

            Applied.Add(command);
            Host.Publish(Engine.Apply(command));
            Network.DeliverAll();
        }

        /// <summary>Juega hasta el final de la partida.</summary>
        public void PlayToEnd(int maxSteps = 5000)
        {
            Start();
            for (int i = 0; i < maxSteps && Engine.State.Phase != GamePhase.GameOver; i++)
            {
                Step();
            }

            if (Engine.State.Phase != GamePhase.GameOver)
            {
                throw new InvalidOperationException("La partida no ha terminado.");
            }
        }

        /// <summary>Misma partida en local (sin red), con los mismos bots y semillas.</summary>
        public static ulong PlayLocalHash(RulesConfig rules, ulong seed, Func<int, IBotStrategy> botOf = null)
        {
            botOf = botOf ?? (_ => new EasyBot());
            var engine = new GameEngine(rules, seed);
            var controllers = new IPlayerController[rules.PlayerCount];
            for (int s = 0; s < rules.PlayerCount; s++)
            {
                controllers[s] = new AIController(botOf(s), new Pcg32Random(BotSeed(seed, s)));
            }

            engine.StartGame();
            for (int i = 0; i < 5000 && engine.State.Phase != GamePhase.GameOver; i++)
            {
                if (engine.State.Phase == GamePhase.RoundOver)
                {
                    engine.Apply(new StartNextRoundCommand(0));
                    continue;
                }

                int seat = engine.State.CurrentSeat;
                PlayCardCommand command = null;
                controllers[seat].RequestCommand(engine.GetView(seat), c => command = c);
                engine.Apply(command);
            }

            return engine.State.ComputeHash();
        }
    }
}
