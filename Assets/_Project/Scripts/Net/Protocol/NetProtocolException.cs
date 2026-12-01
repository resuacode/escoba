using System;

namespace Escoba.Net
{
    /// <summary>Un mensaje recibido está mal formado o es de una versión desconocida.</summary>
    public sealed class NetProtocolException : Exception
    {
        public NetProtocolException(string message) : base(message)
        {
        }
    }
}
