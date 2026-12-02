using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

namespace Escoba.Net.Photon
{
    /// <summary>Resultado de entrar en una sesión de Photon: el transporte o el motivo del fallo.</summary>
    public sealed class FusionSessionResult
    {
        public FusionSessionResult(NetworkRunner runner, FusionTransport transport, string error)
        {
            Runner = runner;
            Transport = transport;
            Error = error;
        }

        /// <summary>Runner de Fusion (null si falló).</summary>
        public NetworkRunner Runner { get; }

        /// <summary>Transporte listo para usar (null si falló).</summary>
        public FusionTransport Transport { get; }

        /// <summary>Descripción del fallo; null si todo fue bien.</summary>
        public string Error { get; }

        public bool Ok => Error == null;
    }

    /// <summary>
    /// Crea o se une a una sesión de Photon Fusion en Shared Mode con el nombre dado (el código de sala).
    /// Quien entra primero es el Master Client y, por tanto, el host de la partida. No usa escenas ni
    /// objetos de red: solo el canal de datos fiables de <see cref="FusionTransport"/>.
    /// </summary>
    public static class FusionSessionLauncher
    {
        /// <summary>Entra en la sesión <paramref name="sessionName"/> (se crea si no existe).</summary>
        /// <param name="owner">Objeto al que se añade el <see cref="NetworkRunner"/>.</param>
        /// <param name="sessionName">Código de la sala.</param>
        /// <param name="maxPlayers">Número máximo de jugadores de la sala (2-4).</param>
        public static async Task<FusionSessionResult> StartAsync(GameObject owner, string sessionName, int maxPlayers)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            if (string.IsNullOrWhiteSpace(sessionName))
            {
                throw new ArgumentException("Falta el código de la sala.", nameof(sessionName));
            }

            NetworkRunner runner = owner.AddComponent<NetworkRunner>();
            runner.ProvideInput = false;
            var args = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = sessionName,
                PlayerCount = maxPlayers,
            };
            StartGameResult result = await runner.StartGame(args);

            if (!result.Ok)
            {
                UnityEngine.Object.Destroy(runner);
                return new FusionSessionResult(null, null, $"{result.ShutdownReason}: {result.ErrorMessage}");
            }

            return new FusionSessionResult(runner, new FusionTransport(runner), null);
        }
    }
}
