using System.Runtime.CompilerServices;

// Los tests pueden construir estados explícitos usando la API interna del Core.
[assembly: InternalsVisibleTo("Escoba.Tests.EditMode")]

// La capa de red reconstruye vistas y puntuaciones recibidas (deserialización).
[assembly: InternalsVisibleTo("Escoba.Net")]
