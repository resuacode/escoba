using System;
using System.Collections;
using System.Threading.Tasks;
using Escoba.Net.Photon;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace Escoba.Tests.PlayMode
{
    /// <summary>
    /// Prueba de integración contra la nube de Photon: un runner crea una sala de Shared Mode. Necesita
    /// internet y el App ID en <c>PhotonAppSettings</c>, así que es explícita: no corre con la suite
    /// normal ni en CI (se lanza a mano por nombre). El intercambio entre dos jugadores no se automatiza
    /// aquí (dos runners en un mismo proceso exigen el modo multipar de Fusion con escenas de red y no
    /// resulta fiable dentro del Test Runner): se prueba a mano con dos instancias del juego.
    /// </summary>
    [Category("Integration")]
    public class PhotonIntegrationTests
    {
        private const float ConnectSeconds = 40f;

        [UnityTest, Explicit("Requiere internet y el App ID de Photon")]
        public IEnumerator SingleRunner_CreatesASharedRoomAndIsTheHost()
        {
            string room = "esc-it-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            var owner = new GameObject("Photon host");
            Task<FusionSessionResult> start = FusionSessionLauncher.StartAsync(owner, room, 2);

            float deadline = Time.realtimeSinceStartup + ConnectSeconds;
            while (!start.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(start.IsCompleted, Is.True, "Tiempo agotado al entrar en la sala de Photon");
            Assert.That(start.IsFaulted, Is.False, start.Exception?.ToString());
            FusionSessionResult session = start.Result;
            Assert.That(session.Ok, Is.True, session.Error);
            FusionTransport transport = session.Transport;

            try
            {
                Assert.That(transport.IsHost, Is.True, "el primero en entrar es el Master Client");
                Assert.That(transport.LocalPeerId, Is.GreaterThan(0));
                Assert.That(transport.HostPeerId, Is.EqualTo(transport.LocalPeerId));
                Assert.That(transport.RemotePeerIds, Is.Empty);

                // Enviar a un par que no existe se descarta con un aviso, sin excepción.
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no está en la sesión"));
                Assert.DoesNotThrow(() => transport.Send(99, new byte[] { 1, 2, 3 }));
            }
            finally
            {
                transport.Detach();
                _ = session.Runner.Shutdown();
            }

            yield return new WaitForSeconds(1f);
            UnityEngine.Object.Destroy(owner);
        }
    }
}
