using System.Collections;
using System.Collections.Generic;
using Escoba.AI;
using Escoba.App;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Escoba.Tests.PlayMode
{
    /// <summary>
    /// Partida online en la escena real con red en memoria: un lado es la escena (host o cliente) y el
    /// otro un participante sin interfaz. Cualquier Debug.LogError (p. ej. la mesa del cliente no
    /// coincide con la vista del host) hace fallar el test.
    /// </summary>
    public class OnlineGamePlayTests
    {
        private const float TimeoutSeconds = 120f;

        private static IEnumerator EnsureAppContext()
        {
            if (!AppContext.IsInitialized)
            {
                SceneManager.LoadScene(SceneNames.Boot);
                yield return null;
                yield return null;
            }
        }

        private static IEnumerator LoadGame(MatchConfig config, System.Action<GameController> onLoaded)
        {
            AppContext.PendingMatch = config;
            GameController controller = null;
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                controller = Object.FindFirstObjectByType<GameController>();
                controller.ConfigureAutoPlay(true, 40f);
            }

            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(SceneNames.Game);
            yield return null;
            SceneManager.sceneLoaded -= OnLoaded;
            Assert.That(controller, Is.Not.Null);
            onLoaded(controller);
        }

        private static RulesPreset DefaultPreset() => AppContext.Settings.Presets[AppContext.Settings.DefaultPresetIndex];

        [UnityTest]
        public IEnumerator Host_WithRemoteClients_PlaysAFullGame([Values(2, 3)] int players)
        {
            yield return EnsureAppContext();
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            var remoteSeats = new Dictionary<int, int>();
            var clients = new List<ClientSession>();
            for (int seat = 1; seat < players; seat++)
            {
                INetworkTransport transport = network.CreatePeer();
                remoteSeats[transport.LocalPeerId] = seat;
                var client = new ClientSession(transport, hostTransport.LocalPeerId);
                var bot = new AIController(new EasyBot(), new Pcg32Random((ulong)seat + 10));
                client.UpdateReceived += (events, view) =>
                {
                    if (view.IsMyTurn)
                    {
                        bot.RequestCommand(view, client.SendCommand);
                    }
                };
                clients.Add(client);
                client.SendReady(); // Como haría su escena de partida al cargar.
            }

            OnlineLink link = OnlineLink.ForHost(hostTransport, remoteSeats);
            GameController controller = null;
            yield return LoadGame(MatchConfig.OnlineHost(DefaultPreset(), BotDifficulty.Easy, players, false, 0, link, 5), c => controller = c);

            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!controller.IsGameOver && Time.realtimeSinceStartup < deadline)
            {
                network.DeliverAll();
                yield return null;
            }

            network.DeliverAll();
            Assert.That(controller.IsGameOver, Is.True, "la partida online no terminó a tiempo");
            Assert.That(controller.State.Phase, Is.EqualTo(GamePhase.GameOver));
            foreach (ClientSession client in clients)
            {
                Assert.That(client.LastView.Phase, Is.EqualTo(GamePhase.GameOver), "cada cliente debe recibir el final");
                Assert.That(client.MalformedCount, Is.EqualTo(0));
            }
        }

        [UnityTest]
        public IEnumerator Client_RendersTheHostGameAndPlaysItsSeat([Values(2, 4)] int players)
        {
            yield return EnsureAppContext();
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            INetworkTransport clientTransport = network.CreatePeer();
            int clientSeat = players - 1;

            RulesConfig rules = DefaultPreset().ToRulesConfig(players, false);
            var engine = new GameEngine(rules, 9);
            var host = new HostSession(engine, hostTransport);
            var controllers = new IPlayerController[players];
            for (int seat = 0; seat < players; seat++)
            {
                controllers[seat] = seat == clientSeat
                    ? host.AddRemote(clientTransport.LocalPeerId, seat)
                    : new AIController(new EasyBot(), new Pcg32Random((ulong)seat + 20));
            }

            OnlineLink link = OnlineLink.ForClient(clientTransport, hostTransport.LocalPeerId);
            GameController controller = null;
            yield return LoadGame(MatchConfig.OnlineClient(players, false, clientSeat, link), c => controller = c);

            bool started = false;
            PlayCardCommand waiting = null;
            bool requested = false;
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!controller.IsGameOver && Time.realtimeSinceStartup < deadline)
            {
                network.DeliverAll();
                if (!started)
                {
                    if (host.AllRemotesReady) // El cliente avisa al cargar la escena.
                    {
                        host.Publish(engine.StartGame());
                        started = true;
                    }
                }
                else if (engine.State.Phase == GamePhase.RoundOver)
                {
                    host.Publish(engine.Apply(new StartNextRoundCommand(0)));
                }
                else if (engine.State.Phase == GamePhase.Playing)
                {
                    int seat = engine.State.CurrentSeat;
                    if (!requested)
                    {
                        waiting = null;
                        controllers[seat].RequestCommand(engine.GetView(seat), c => waiting = c);
                        requested = true;
                    }

                    if (waiting != null)
                    {
                        PlayCardCommand command = waiting;
                        waiting = null;
                        requested = false;
                        host.Publish(engine.Apply(command));
                    }
                }

                yield return null;
            }

            network.DeliverAll();
            Assert.That(controller.IsGameOver, Is.True, "el cliente no llegó al final de la partida");
            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.GameOver));
            Assert.That(controller.ClientView, Is.Not.Null);
            Assert.That(controller.ClientView.Seat, Is.EqualTo(clientSeat));
            Assert.That(controller.ClientView.WinnerSide, Is.EqualTo(engine.State.WinnerSide));
            Assert.That(controller.State, Is.Null, "el cliente no tiene motor local");
        }
    }
}
