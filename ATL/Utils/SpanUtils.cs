using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using ATL;

namespace ATL
{
    /// <summary>
    /// Misc. utilities for Spans
    /// </summary>
    internal static partial class SpanUtils
    {
        /// <summary>
        /// Decode an unsigned Big-Endian 16-bit integer from the given array of bytes,
        /// starting from the given offset
        /// </summary>
        /// <param name="data">ReadOnlySpan bytes to read value from</param>
        /// <param name="offset">Offset to read value from. The offset is updated with the bytes read</param>
        /// <returns>Decoded value</returns>
        public static ushort ReadUInt16BigEndian(this ReadOnlySpan<byte> data, ref int offset)
        {
            var value = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));
            offset += 2;
            return value;
        }


        /// <summary>
        /// Decode an unsigned Big-Endian 32-bit integer from the given array of bytes,
        /// starting from the given offset
        /// </summary>
        /// <param name="data">ReadOnlySpan bytes to read value from</param>
        /// <param name="offset">Offset to read value from. The offset is updated with the bytes read</param>
        /// <param name="bytes">The count of bytes</param>
        /// <returns>Decoded value</returns>
        public static uint ReadUInt32BigEndian(this ReadOnlySpan<byte> data, ref int offset, int bytes)
        {
            Span<byte> span = stackalloc byte[4];
            data[offset..].CopyTo(span.Slice(4 - bytes, bytes));
            var value = BinaryPrimitives.ReadUInt32BigEndian(span);
            offset += bytes;

            return value;
        }

        /// <summary>
        /// Decode a signed Big-Endian 32-bit integer from the given array of bytes,
        /// starting from the given offset
        /// </summary>
        /// <param name="data">ReadOnlySpan bytes to read value from</param>
        /// <param name="offset">Offset to read value from. The offset is updated with the bytes read</param>
        /// <param name="bytes">The count of bytes</param>
        /// <returns>Decoded value</returns>
        public static int ReadInt32BigEndian(this ReadOnlySpan<byte> data, ref int offset, int bytes)
        {
            Span<byte> span = stackalloc byte[4];
            data[offset..].CopyTo(span.Slice(4 - bytes, bytes));
            var value = BinaryPrimitives.ReadInt32BigEndian(span);
            offset += bytes;

            return value;
        }

        /// <summary>
        /// Read a fixed length string. Any trailing '\0' are trimmed.
        /// </summary>
        /// <param name="data">The span from which to read.</param>
        /// <param name="length">Length of the string read</param>
        /// <param name="offset">The offset is incremented by length</param>
        /// <param name="encoding">Optional encoding of the string</param>
        /// <returns></returns>
        public static string ReadString(this ReadOnlySpan<byte> data, int length, ref int offset, Encoding encoding = null)
        {
            encoding ??= Encoding.UTF8;

            var span = data.Slice(offset, length);
            span = span.TrimEnd((byte)0x0);

            if (span.Length == 0)
                return "";
            offset += length;

            return encoding.GetString(span);
        }

        /// <summary>
        /// Decode a signed Big-Endian 64-bit integer from the given array of bytes,
        /// starting from the given offset
        /// </summary>
        /// <param name="data">ReadOnlySpan bytes to read value from</param>
        /// <param name="offset">Offset to read value from. The offset is updated with the bytes read</param>
        /// <returns>Decoded value</returns>
        public static long ReadInt64BigEndian(this ReadOnlySpan<byte> data, ref int offset)
        {
            if (offset + 8 > data.Length) throw new InvalidDataException($"Value should at least contain 8 bytes; actual size={data.Length - offset} bytes");
            var value = BinaryPrimitives.ReadInt64BigEndian(data.Slice(offset, 8));
            offset += 8;
            return value;
        }


        /// <summary>
        /// Read a C style zero terminated string.
        /// </summary>
        /// <param name="data">The span from which to read.</param>
        /// <param name="length">Length of the string read</param>
        /// <param name="encoding">Optional encoding of the string</param>
        /// <returns></returns>
        public static string ReadStringZ(this ReadOnlySpan<byte> data, out int length, Encoding? encoding = null)
        {
            encoding ??= Encoding.UTF8;

            length = data.Length;
            var idx = data.IndexOf((byte)0);
            if (idx != -1)
            {
                length = idx;
            }

            // no point making an expensive call
            if (length == 0) return "";

            var slice = data.Slice(0, length);
            return encoding.GetString(slice);
        }

        /// <summary>
        /// Read a C style zero terminated string.
        /// </summary>
        /// <param name="data">The span from which to read.</param>
        /// <param name="start">The starting index</param>
        /// <param name="length">Length of the string</param>
        /// <param name="encoding">Optional encoding of the string</param>
        /// <returns></returns>
        public static string ReadStringZ(this ReadOnlySpan<byte> data, int start, int length, Encoding? encoding = null)
        {
            encoding ??= Encoding.UTF8;

            var slice = data.Slice(start, length);
            var idx = slice.IndexOf((byte)0);
            if (idx != -1)
            {
                length = idx;
            }

            // no point making an expensive call
            if (length == 0) return "";

            slice = slice.Slice(0, length);
            return encoding.GetString(slice);
        }


        /// <summary>
        /// Decode an unsigned Little-Endian 32-bit integer from the given array of bytes,
        /// starting from the given offset
        /// </summary>
        /// <param name="data">ReadOnlySpan bytes to read value from</param>
        /// <param name="offset">Offset to read value from. The offset is updated with the bytes read</param>
        /// <returns>Decoded value</returns>
        public static int ReadInt32LittleEndian(this ReadOnlySpan<byte> data, ref int offset)
        {
            if (offset + 4 > data.Length) throw new InvalidDataException($"Value should at least contain 4 bytes; actual size={data.Length - offset} bytes");
            var value = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, 4));
            offset += 4;
            return value;
        }

        /// <summary>
        /// Decode an unsigned Big-Endian 32-bit integer from the given array of bytes,
        /// starting from the given offset
        /// </summary>
        /// <param name="data">ReadOnlySpan bytes to read value from</param>
        /// <param name="offset">Offset to read value from. The offset is updated with the bytes read</param>
        /// <returns>Decoded value</returns>
        public static int ReadInt32BigEndian(this ReadOnlySpan<byte> data, ref int offset)
        {
            if (offset + 4 > data.Length) throw new InvalidDataException($"Value should at least contain 4 bytes; actual size={data.Length - offset} bytes");
            var value = BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset, 4));
            offset += 4;
            return value;
        }

        /// <summary>
        /// Returns a slice of the span
        /// </summary>
        /// <param name="data">The span from which to cut the slice</param>
        /// <param name="length">Length of the slice to cut</param>
        /// <param name="offset">The starting position. This is updated by the bytes sliced.</param>
        /// <returns></returns>
        /// <exception cref="InvalidDataException"></exception>
        public static Span<byte> ReadSpan(this Span<byte> data, int length, ref int offset)
        {
            if (data.Length - offset < length) throw new InvalidDataException($"Value should at least contain {length} bytes after offset; actual size={data.Length - offset} bytes");
            var value = data.Slice(offset, length);
            offset += length;
            return value;
        }

        /// <summary>
        /// Decode an unsigned Big-Endian 24-bit integer from the given array of bytes, starting from the given offset
        /// </summary>
        /// <param name="data">Array of bytes to read value from</param>
        /// <param name="offset">Offset to read value from (default : 0)</param>
        /// <returns>Decoded value</returns>
        public static uint DecodeBEUInt24(ReadOnlySpan<byte> data, int offset = 0)
        {
            if (data.Length - offset < 3) throw new InvalidDataException($"Value should at least contain 3 bytes after offset; actual size={data.Length - offset} bytes");
            return (uint)(data[offset] << 16 | data[offset + 1] << 8 | data[offset + 2]);
        }

        /// <summary>
        /// Decode a signed 32-bit integer from a 4-byte array using the "synch-safe" convention
        /// as to ID3v2 definition (§6.2)
        /// NB : The actual capacity of the integer thus reaches 28 bits
        /// </summary>
        /// <param name="data">4-byte array containing to convert</param>
        /// <returns>Decoded Int32</returns>
        public static int DecodeSynchSafeInt32(ReadOnlySpan<byte> data)
        {
            if (data.Length < 4) throw new ArgumentException($"Array length has to be at least 4 bytes; found : {data.Length} bytes");

            return
                data[0] * 0x200000 + //2^21
                data[1] * 0x4000 + //2^14
                data[2] * 0x80 + //2^7
                data[3];
        }

        /// <summary>
        /// Extracts an integer from the given byte Span, using the given bits position and count, with little-endian convention
        /// Credits go to https://stackoverflow.com/questions/63788666/c-sharp-fastest-method-get-integer-from-part-of-bits
        /// </summary>
        /// <param name="source">Span to read data from</param>
        /// <param name="bitPosition">Position of the first _bit_ to read (scale is x8 compared to classic byte positioning)</param>
        /// <param name="bitCount">Number of bits to read</param>
        public static int ReadBits(ReadOnlySpan<byte> source, int bitPosition, int bitCount)
        {
            if (bitPosition + bitCount > source.Length * 8) throw new NotSupportedException("Incompatible parameters");
            if (bitPosition + bitCount > 32) throw new NotSupportedException("Only supports 32-bit input or less");

            Span<byte> buffer = stackalloc byte[4];
            source[..Math.Min(4, source.Length)].CopyTo(buffer);
            int full = BinaryPrimitives.ReadInt32LittleEndian(buffer);
            int mask = (bitCount == 32) ? int.MaxValue : (1 << bitCount) - 1;
            return (full >> bitPosition) & mask;
        }

        /// <summary>
        /// Extracts an integer from the given byte Span, using the given bits position and count, with big-endian convention
        /// </summary>
        /// <param name="source">Span to read data from</param>
        /// <param name="bitPosition">Position of the first _bit_ to read (scale is x8 compared to classic byte positioning)</param>
        /// <param name="bitCount">Number of bits to read</param>
        public static uint ReadBitsBE(ReadOnlySpan<byte> source, int bitPosition, int bitCount)
        {
            if (bitPosition + bitCount > source.Length * 8) throw new NotSupportedException("Incompatible parameters");
            if (bitCount is < 1 or > 32) throw new NotSupportedException("Only supports 32-bit input or less");

            int byteIndex = bitPosition >> 3; // startBit / 8
            int bitOffset = bitPosition & 7; // startBit % 8
            int bytesNeeded = (bitOffset + bitCount + 7) >> 3;

            ulong raw;
            if (byteIndex + 8 <= source.Length)
            {
                // Fast path: 1 unaligned 64-bit load + hardware BSWAP
                raw = BinaryPrimitives.ReadUInt64BigEndian(source.Slice(byteIndex));
            }
            else
            {
                // Safe fallback near the end of the buffer (reads 1 to 5 bytes)
                raw = 0;
                for (int i = 0; i < bytesNeeded; i++)
                {
                    raw |= (ulong)source[byteIndex + i] << (56 - (i << 3));
                }
            }

            // Shift target bits to the least-significant position and mask
            int rightShift = 64 - bitOffset - bitCount;
            uint mask = bitCount == 32 ? uint.MaxValue : (1u << bitCount) - 1;

            return (uint)((raw >> rightShift) & mask);
        }

        public static void WriteUInt16(Stream s, ushort data, Span<byte> buffer)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(buffer, data);
            s.Write(buffer[..2]);
        }

        public static void WriteInt32(Stream s, int data, Span<byte> buffer)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buffer, data);
            s.Write(buffer[..4]);
        }

        public static void WriteUInt32(Stream s, uint data, Span<byte> buffer)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buffer, data);
            s.Write(buffer[..4]);
        }

        public static void WriteBEInt32(Stream s, int data, Span<byte> buffer)
        {
            BinaryPrimitives.WriteInt32BigEndian(buffer, data);
            s.Write(buffer[..4]);
        }

        public static void WriteBEUInt32(Stream s, uint data, Span<byte> buffer)
        {
            BinaryPrimitives.WriteUInt32BigEndian(buffer, data);
            s.Write(buffer[..4]);
        }

        public static void WriteUInt64(Stream s, ulong data, Span<byte> buffer)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(buffer, data);
            s.Write(buffer[..8]);
        }

        public static Span<byte> Concat(Span<byte> span1, Span<byte> span2)
        {
            int targetLen = span1.Length + span2.Length;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(targetLen);
            try
            {
                span1.CopyTo(buffer);
                span2.CopyTo(buffer.AsSpan(span1.Length));
                return buffer.AsSpan()[..targetLen];
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }
}


internal static class AtomUtils
{
    // this should be moved to MP4 or its own file.
    // don't belong to SpanUtils

    /// <summary>
    /// Creates an enumerable object that can enumerate over atoms in the span.
    /// The data for the atom points into the span.
    /// </summary>
    /// <param name="span">The span to parse</param>
    /// <returns></returns>
    public static AtomEnumerable EnumerateAtoms(this Span<byte> span)
    {
        return new AtomEnumerable(span);
    }

    /// <summary>
    /// Try to find an atom with a given atomType
    /// The data for the atom is read into memory.
    /// </summary>
    /// <param name="span">The span to parse</param>
    /// <param name="atomType">The atom type to locate</param>
    /// <param name="outAtom">The atom if found</param>
    /// <returns>true if the atom of the type is found</returns>
    public static bool TryFindAtom(this Span<byte> span, ReadOnlySpan<byte> atomType, out AtomEnumerable.Atom outAtom)
    {
        foreach (var atom in span.EnumerateAtoms())
        {
            if (atom.AtomType.SequenceEqual(atomType))
            {
                outAtom = atom;
                return true;
            }
        }

        outAtom = default;
        return false;
    }

    /// <summary>
    /// Creates an enumerable object that can enumerate over atoms in the stream.
    /// The stream must be positioned at the start on an atom before the call.
    /// The data for the atom is read into memory.
    /// The atom must be disposed to release allocated memory.
    /// If the atom is found the stream is positioned at the start of the next atom. Otherwise, the position is indeterminate.
    /// </summary>
    /// <param name="stream">The stream to read from</param>
    /// <param name="limit">The number of bytes to read</param>
    /// <param name="storage">Candidate for backing storage. The storage is reused for each atom.</param>
    /// <returns></returns>
    public static StreamAtomEnumerable EnumerateAtoms(this Stream stream, long limit, Span<byte> storage)
    {
        return StreamAtomEnumerable.Create(stream, limit, storage);
    }

    /// <summary>
    /// Creates an enumerable object that can enumerate over atom headers in the stream.
    /// The stream must be positioned at the start on an atom before the call.
    /// If the atom header is found the stream is positioned at the start of the atom data.
    /// Otherwise, the position is indeterminate.
    /// </summary>
    /// <param name="stream">The stream to read from</param>
    /// <param name="limit">The number of bytes to read</param>
    /// <returns></returns>
    public static StreamAtomHeaderEnumerable EnumerateAtomHeaders(this Stream stream, long limit)
    {
        return new StreamAtomHeaderEnumerable(stream, limit);
    }

    /// <summary>
    /// Tries to parse an atom header at the current stream position.
    /// If the header is found, the stream is positioned at the start of the atom data.
    /// Otherwise, the position is indeterminate.
    /// </summary>
    /// <param name="stream">The stream to read from</param>
    /// <param name="limit">The number of bytes to read</param>
    /// <param name="atomHeader"></param>
    /// <returns></returns>
    public static bool TryParseAtomHeader(Stream stream, long limit, out AtomHeader atomHeader)
    {
        Span<byte> buffer64 = stackalloc byte[8];
        var buffer32 = buffer64[..4];

        atomHeader = default;

        var atomPos = stream.Position;
        var pos = atomPos;
        var headerSize = 8;

        if (stream.Read(buffer64) < buffer64.Length)
            return false;

        long atomSize = BinaryPrimitives.ReadUInt32BigEndian(buffer32);
        var atomType = Commons.Utils.Latin1Encoding.GetString(buffer64[4..]);

        // if (!IsValidName(span[atomType]))
        //     return false;
        pos += 4;

        if (atomSize == 0)
        {
            // we should never be here
            atomSize = (stream.Length - pos);
        }
        else if (atomSize == 1)
        {
            _ = stream.Read(buffer64);
            atomSize = BinaryPrimitives.ReadInt64BigEndian(buffer64);
            headerSize = 16;
        }

        if ((atomSize - headerSize) > (limit - pos))
            return false;

        atomHeader = new AtomHeader(atomPos, (int)atomSize, headerSize, atomType);
        return true;
    }

    public static bool IsValidAtomName(Span<byte> atomType)
    {
        // length must be 4 chars
        if (atomType.Length != 4) return false;

        // first char should be 0xA9 or alpha or '-'
        var p1 = (atomType[0] == 0xA9)
            || ((atomType[0] >= 'A') && (atomType[0] <= 'Z'))
            || ((atomType[0] >= 'a') && (atomType[0] <= 'z'))
            || (atomType[0] == '-');
        if (!p1)
            return false;

        // the last three chars must be alpha
        var slice = atomType[1..];
        var c1 =
            (slice.IndexOfAnyExceptInRange((byte)'A', (byte)'Z') == -1)
            || (slice.IndexOfAnyExceptInRange((byte)'a', (byte)'z') == -1);

        var c2 = atomType.SequenceEqual("----"u8);

        return c1 || c2;
    }

    internal ref struct AtomEnumerable
    {
        private readonly Span<byte> _span;
        private int _pos;
        private Atom _atom;

        public AtomEnumerable(Span<byte> span)
        {
            _span = span;
            _pos = 0;
        }

        public AtomEnumerable GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_pos >= (_span.Length - 16))
                return false;

            return TryParseAtom(_span, out _atom);
        }

        public Atom Current => _atom;

        bool TryParseAtom(Span<byte> span, out Atom atom)
        {
            atom = default;

            var headerSize = 8;

            var pos = _pos;

            var atomSize = span.ReadInt32BigEndian(ref pos);
            var atomType = new Range(pos, (pos + 4));

            // if (!IsValidName(span[atomType]))
            //     return false;
            pos += 4;

            if (atomSize > (span.Length - _pos))
            {
                return false;
            }

            if (atomSize == 0)
            {
                atomSize = (span.Length - _pos);
            }
            else if (atomSize == 1)
            {
                atomSize = (int)span.ReadInt64BigEndian(ref pos);
                headerSize = 16;
            }

            if ((atomSize - headerSize) > (span.Length - pos))
                return false;

            atom = new Atom(span, _pos, atomSize, headerSize, atomType);

            _pos += atomSize;
            return true;
        }

        public readonly ref struct Atom
        {
            private readonly Span<byte> _span;
            public readonly int AtomPos;
            public readonly int AtomSize;
            public readonly int HeaderSize;
            private readonly Range _atomType;

            public Atom(Span<byte> span, int atomPos, int atomSize, int headerSize, Range atomType)
            {
                _span = span;
                AtomPos = atomPos;
                AtomSize = atomSize;
                HeaderSize = headerSize;
                _atomType = atomType;
            }

            public int DataSize => AtomSize - HeaderSize;

            public Span<byte> Data => _span.Slice(AtomPos + HeaderSize, DataSize);

            public Span<byte> AtomType => _span[_atomType];
        }
    }


    internal ref struct StreamAtomEnumerable
    {
        public static StreamAtomEnumerable Create(Stream stream, long limit, Span<byte> storage)
            => new StreamAtomEnumerable(stream, limit, storage);

        private readonly Stream _stream;
        private readonly Span<byte> _storage;
        private readonly long _limit;
        private StreamAtom _atom;

        private StreamAtomEnumerable(Stream stream, long limit, Span<byte> storage)
        {
            _storage = storage;
            _stream = stream;
            _limit = stream.Position + limit;
        }

        public StreamAtomEnumerable GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_stream.Position >= (_limit - 16))
                return false;

            return TryParseAtom(_stream, _storage, out _atom);
        }

        public StreamAtom Current => _atom;

        private bool TryParseAtom(Stream stream, Span<byte> storage, out StreamAtom atom)
        {
            atom = default;
            if (!TryParseAtomHeader(stream, _limit, out var atomHeader))
            {
                return false;
            }

            var block = RentedBlock<byte>.Create(atomHeader.DataSize, storage);
            var span = block.AsSpan();
            if (stream.ReadAtLeast(span, span.Length) < span.Length)
                return false;

            atom = new StreamAtom(block, atomHeader);

            return true;
        }

        internal ref struct StreamAtom
        {
            private RentedBlock<byte> _block;
            private AtomHeader _atomHeader;

            internal StreamAtom(RentedBlock<byte> block, AtomHeader atomHeader)
            {
                _block = block;
                _atomHeader = atomHeader;
            }

            public long AtomPos => _atomHeader.AtomPos;
            public int AtomSize =>  _atomHeader.AtomSize;
            public string AtomType => _atomHeader.AtomType;
            public int HeaderSize => _atomHeader.HeaderSize;
            public int DataSize => (int)(_atomHeader.DataSize);

            public Span<byte> Data => _block.AsSpan();

            public void Dispose()
            {
                _block.Dispose();
            }
        }
    }

    internal struct StreamAtomHeaderEnumerable
    {
        private readonly Stream _stream;
        private readonly long _limit;
        private AtomHeader _atomHeader;
        private int _state;

        internal StreamAtomHeaderEnumerable(Stream stream, long limit)
        {
            _stream = stream;
            _limit = stream.Position + limit;
            _state = 0; // iteration not started
        }

        public StreamAtomHeaderEnumerable GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_stream.Position >= (_limit - 16))
                return false;

            // reposition to the start of end of current atom
            if (_state != 0)
            {
                _stream.Position = _atomHeader.AtomPos + _atomHeader.AtomSize;
            }

            var found = TryParseAtomHeader(_stream, out _atomHeader);
            _state = 1;

            return found;
        }

        public AtomHeader Current => _atomHeader;

        private bool TryParseAtomHeader(Stream stream, out AtomHeader atomHeader)
        {
            return AtomUtils.TryParseAtomHeader(stream, _limit, out atomHeader);
        }
    }

    internal readonly struct AtomHeader
    {
        public readonly long AtomPos;
        public readonly int AtomSize;
        public readonly int HeaderSize;
        public readonly string AtomType;

        public AtomHeader(long atomPos, int atomSize, int headerSize, string atomType)
        {
            AtomPos = atomPos;
            AtomSize = atomSize;
            HeaderSize = headerSize;
            AtomType = atomType;
        }

        public int DataSize => (int)(AtomSize - HeaderSize);
    }
}