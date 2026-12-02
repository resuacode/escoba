namespace Escoba.Net
{
    /// <summary>Lector binario del formato de <see cref="ByteWriter"/>. Lanza <see cref="NetProtocolException"/> si faltan datos.</summary>
    public sealed class ByteReader
    {
        private readonly byte[] _data;
        private int _position;

        public ByteReader(byte[] data)
        {
            _data = data ?? throw new System.ArgumentNullException(nameof(data));
        }

        /// <summary>Bytes que quedan por leer.</summary>
        public int Remaining => _data.Length - _position;

        public int ReadByte()
        {
            Require(1);
            return _data[_position++];
        }

        public bool ReadBool()
        {
            int value = ReadByte();
            if (value > 1)
            {
                throw new NetProtocolException("Booleano no válido.");
            }

            return value == 1;
        }

        /// <summary>Lee un valor guardado con <see cref="ByteWriter.WriteSmall"/> (255 = -1).</summary>
        public int ReadSmall()
        {
            int value = ReadByte();
            return value == 255 ? -1 : value;
        }

        public int ReadInt()
        {
            Require(4);
            int value = _data[_position] | (_data[_position + 1] << 8) | (_data[_position + 2] << 16) | (_data[_position + 3] << 24);
            _position += 4;
            return value;
        }

        /// <summary>Lee un texto escrito con <see cref="ByteWriter.WriteString"/>.</summary>
        public string ReadString()
        {
            int length = ReadByte();
            Require(length);
            string value = System.Text.Encoding.UTF8.GetString(_data, _position, length);
            _position += length;
            return value;
        }

        private void Require(int count)
        {
            if (Remaining < count)
            {
                throw new NetProtocolException("Mensaje truncado.");
            }
        }
    }
}
