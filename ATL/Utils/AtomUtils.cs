using System;
using System.Buffers.Binary;
using System.IO;
using Commons;

namespace ATL;

internal static class AtomUtils
{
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
    /// The atom's Dispose must be invoked to release allocated memory.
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
    /// <param name="limit">The number of bytes to limit the read</param>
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
        var atomType = Utils.Latin1Encoding.GetString(buffer64[4..]);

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
            private readonly AtomHeader _atomHeader;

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

        public int DataSize => AtomSize - HeaderSize;
    }
}