using Fusion;
using UnityEngine;

namespace Escoba.Net.Photon
{
    /// <summary>Resultado de entrar en una sesión de Photon: el transporte o el motivo del fallo.</summary>
    public sealed class FusionSessionResult
    {
        public FusionSessionResult(GameObject owner, NetworkRunner runner, FusionTransport transport, string error)
        {
            Owner = owner;
            Runner = runner;
            Transport = transport;
            Error = error;
        }

        /// <summary>Objeto que aloja el runner (null si falló).</summary>
        public GameObject Owner { get; }

        /// <summary>Runner de Fusion (null si falló).</summary>
        public NetworkRunner Runner { get; }

        /// <summary>Transporte listo para usar (null si falló).</summary>
        public FusionTransport Transport { get; }

        /// <summary>Descripción del fallo; null si todo fue bien.</summary>
        public string Error { get; }

        public bool Ok => Error == null;

        /// <summary>
        /// Cierra la sala a nuevos jugadores y la oculta del listado (al empezar la partida). Solo el
        /// Master Client puede hacerlo; si Photon lo rechaza no pasa nada grave: el host ya no admite a nadie.
        /// </summary>
        public void CloseToNewPlayers()
        {
            try
            {
                if (Runner != null && Runner.IsRunning && Runner.SessionInfo.IsValid)
                {
                    Runner.SessionInfo.IsOpen = false;
                    Runner.SessionInfo.IsVisible = false;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Escoba.Net] No se pudo cerrar la sala en Photon: {e.Message}");
            }
        }

        /// <summary>Sale de la sala: deja de escuchar, cierra el runner y destruye su objeto.</summary>
        public void Shutdown()
        {
            if (Runner == null)
            {
                return;
            }

            Transport.Detach();
            _ = Runner.Shutdown();
            if (Owner != null)
            {
                Object.Destroy(Owner);
            }
        }
    }
}
