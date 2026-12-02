using System;
using System.Collections.Generic;

namespace Escoba.Net
{
    /// <summary>Escritor binario compacto y determinista (little-endian) para los mensajes de red.</summary>
    public sealed class ByteWriter
    {
        private readonly List<byte> _bytes = new List<byte>(64);

        /// <summary>Número de bytes escritos.</summary>
        public int Length => _bytes.Count;

        public void WriteByte(int value)
        {
            if (value < 0 || value > 255)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Debe caber en un byte.");
            }

            _bytes.Add((byte)value);
        }

        public void WriteBool(bool value) => _bytes.Add(value ? (byte)1 : (byte)0);

        /// <summary>Escribe un entero con signo pequeño (-1..254) en un byte; -1 se guarda como 255.</summary>
        public void WriteSmall(int value)
        {
            if (value < -1 || value > 254)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Debe estar entre -1 y 254.");
            }

            _bytes.Add(value < 0 ? (byte)255 : (byte)value);
        }

        public void WriteInt(int value)
        {
            _bytes.Add((byte)value);
            _bytes.Add((byte)(value >> 8));
            _bytes.Add((byte)(value >> 16));
            _bytes.Add((byte)(value >> 24));
        }

        /// <summary>Escribe un texto corto en UTF-8 (longitud de hasta 255 bytes en un byte).</summary>
        public void WriteString(string value)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value ?? string.Empty);
            if (bytes.Length > 255)
            {
                throw new ArgumentException("El texto ocupa más de 255 bytes.", nameof(value));
            }

            _bytes.Add((byte)bytes.Length);
            _bytes.AddRange(bytes);
        }

        public byte[] ToArray() => _bytes.ToArray();
    }
}
