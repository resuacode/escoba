using System;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

namespace Escoba.Net.Photon
{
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
        /// <param name="advert">
        /// Datos públicos de la sala para el listado de salas. Solo cuentan para quien crea la sesión; quien
        /// se une a una existente pasa null.
        /// </param>
        public static async Task<FusionSessionResult> StartAsync(GameObject owner, string sessionName, int maxPlayers, RoomInfo advert = null)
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
            if (advert != null)
            {
                args.IsVisible = true;
                args.IsOpen = true;
                args.SessionProperties = FusionRoomProperties.ToProperties(advert);
            }

            StartGameResult result = await runner.StartGame(args);

            if (!result.Ok)
            {
                UnityEngine.Object.Destroy(runner);
                return new FusionSessionResult(null, null, null, $"{result.ShutdownReason}: {result.ErrorMessage}");
            }

            return new FusionSessionResult(owner, runner, new FusionTransport(runner), null);
        }
    }
}
