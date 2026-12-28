using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.IO;

/// <summary>
/// Bộ sinh số ngẫu nhiên tất định dựa trên System.Random(seed) đảm bảo tái lập 100% cùng Seed.
/// </summary>
public sealed class DeterministicRng : IRng
{
    private readonly Random _random;

    public int Seed { get; }

    public DeterministicRng(int seed)
    {
        if (seed < 0)
            throw new OutOfDomainParameterException(nameof(seed), $"Seed phải ≥ 0 (nhận {seed}).");
        Seed = seed;
        _random = new Random(seed);
    }

    public double NextDouble() => _random.NextDouble();

    public double NextDouble(double minInclusive, double maxExclusive)
    {
        if (minInclusive >= maxExclusive)
            throw new OutOfDomainParameterException(nameof(minInclusive), "minInclusive phải nhỏ hơn maxExclusive.");
        return minInclusive + _random.NextDouble() * (maxExclusive - minInclusive);
    }
}
