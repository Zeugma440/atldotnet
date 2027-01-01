using System;
using System.Buffers;

namespace ATL;

/// <summary>
/// Encapsulates the renting and releasing memory from ArrayPool.
/// Be sure to declare the variable with 'using' or use a try/finally block to call Dispose.
/// </summary>
/// <typeparam name="T">The type of array to allocate</typeparam>
internal ref struct RentedBlock<T>
{
    // private const int MINIMUM_SIZE = 512;
    // private const uint HI_MASK = (0xFFFFFFFF - MINIMUM_SIZE) + 1;
    // private const uint LO_MASK = MINIMUM_SIZE - 1;

    /// <summary>
    /// A large block size - 80K.
    /// </summary>
    public const int LARGE_BLOCK_SIZE = 80 * 1024;

    public const int MAX_BLOCK_SIZE_32 = 2 << 30;

    private readonly T[]? _data;
    private readonly Span<T> _dataSpan;

    /// <summary>
    /// The size requested for allocation.
    /// </summary>
    public int Size { get; }

    /// <summary>
    /// Allocates an instance of RentedBlock with a backing array from the shared ArrayPool
    /// </summary>
    /// <param name="size">Size of the block to allocate</param>
    /// <exception cref="ArgumentOutOfRangeException">If the size is less than 1</exception>
    private RentedBlock(int size)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1, nameof(size));

        Size = size;
        _data = ArrayPool<T>.Shared.Rent(size);
        _dataSpan = _data.AsSpan(0, size);
    }

    /// <summary>
    /// Allow a span to masquerade as a RentedBlock.
    /// </summary>
    /// <param name="dataSpan">The span to use as the underlying storage.</param>
    private RentedBlock(Span<T> dataSpan)
    {
        _dataSpan = dataSpan;
        Size = _dataSpan.Length;
    }

    /// <summary>
    /// Returns the allocated memory to the shared ArrayPool
    /// </summary>
    public void Dispose()
    {
        if (_data is not null)
        {
            ArrayPool<T>.Shared.Return(_data);
        }
    }

    /// <summary>
    /// Returns the allocated memory as a Span
    /// </summary>
    public Span<T> AsSpan() => _dataSpan;

    /// <summary>
    /// Returns a slice of the allocated memory as a Span
    /// </summary>
    public Span<T> AsSpan(int start, int length) => _dataSpan.Slice(start, length);

    public ArraySegment<T> AsArraySegment() => new ArraySegment<T>(_data, 0, Size);

    /// <summary>
    /// Implicitly converts the RentedBlock memory into a Span
    /// </summary>
    /// <param name="block">The block whose memory to expose</param>
    /// <returns></returns>
    public static implicit operator Span<T>(RentedBlock<T> block) => block.AsSpan();

    /// <summary>
    /// Allocates an instance of RentedBlock with a backing array from the shared ArrayPool
    /// </summary>
    /// <param name="size">Size of the block to allocate</param>
    public static RentedBlock<T> Create(int size) => new RentedBlock<T>(size);

    /// <summary>
    /// Allow a span to masquerade as a RentedBlock.
    /// </summary>
    /// <param name="dataSpan">The span to use as the underlying storage.</param>
    public static RentedBlock<T> Create(Span<T> dataSpan) => new RentedBlock<T>(dataSpan);

    /// <summary>
    /// Allow a span to masquerade as a RentedBlock if the size is less than or equal to the
    /// span size otherwise allocates an instance of RentedBlock with a backing array from the
    /// shared ArrayPool.
    /// </summary>
    /// <param name="size">Size of the block to allocate</param>
    /// <param name="dataSpan">The span to use as the underlying storage if it is big enough.</param>
    public static RentedBlock<T> Create(int size, Span<T> dataSpan) =>
        (size <= dataSpan.Length)
            ? Create(dataSpan.Slice(0, size))
            : Create(size);

}
