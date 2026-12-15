using SkipMaster.Benchmark;
using Xunit;

namespace SkipMaster.Tests;

public class SplitMix64Tests
{
    [Fact]
    public void Derive_KnownVectorSeedZeroIndexZero()
    {
        // эталонный вектор SplitMix64: mix(GoldenGamma) = e220a8397b1dcdaf
        Assert.Equal(unchecked((long)0xE220A8397B1DCDAFUL), SplitMix64.Derive(0, 0));
    }

    [Fact]
    public void Derive_DeterministicAndDistinct()
    {
        long first = SplitMix64.Derive(610001, 0);
        long second = SplitMix64.Derive(610001, 1);

        Assert.Equal(first, SplitMix64.Derive(610001, 0));
        Assert.NotEqual(first, second);
        Assert.NotEqual(SplitMix64.Derive(610001, 1), SplitMix64.Derive(610001, 2));
    }

    [Fact]
    public void Derive_DifferentMastersGiveDifferentSeeds()
    {
        Assert.NotEqual(SplitMix64.Derive(610001, 0), SplitMix64.Derive(610002, 0));
    }
}
