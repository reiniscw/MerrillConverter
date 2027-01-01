namespace MerrillConverter.Core.X3f;

/// <summary>
/// A matrix of numbers in the camera data: floating-point numbers or whole
/// numbers, with one or more dimensions. The values are stored row by row,
/// the last dimension running fastest.
/// </summary>
public sealed class CameraDataMatrix
{
    private readonly double[] _floats;
    private readonly long[] _integers;

    private CameraDataMatrix(int[] dimensions, bool isFloat, double[] floats, long[] integers)
    {
        long count = 1;
        foreach (int dimension in dimensions)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(dimension, nameof(dimensions));
            count *= dimension;
        }
        if (count != floats.Length + integers.Length)
            throw new ArgumentException($"The dimensions give {count} values, but {floats.Length + integers.Length} are given.");

        Dimensions = dimensions;
        IsFloat = isFloat;
        _floats = floats;
        _integers = integers;
    }

    /// <summary>Creates a matrix of floating-point numbers.</summary>
    public static CameraDataMatrix FromFloats(int[] dimensions, double[] values) => new(dimensions, true, values, []);

    /// <summary>Creates a matrix of whole numbers.</summary>
    public static CameraDataMatrix FromIntegers(int[] dimensions, long[] values) => new(dimensions, false, [], values);

    /// <summary>The size of each dimension; empty for a single number.</summary>
    public IReadOnlyList<int> Dimensions { get; }

    /// <summary>True when the matrix holds floating-point numbers.</summary>
    public bool IsFloat { get; }

    /// <summary>Number of values.</summary>
    public int Count => _floats.Length + _integers.Length;

    /// <summary>The values of a matrix of floating-point numbers; empty for whole numbers.</summary>
    public IReadOnlyList<double> Floats => _floats;

    /// <summary>The values of a matrix of whole numbers; empty for floating-point numbers.</summary>
    public IReadOnlyList<long> Integers => _integers;
}
