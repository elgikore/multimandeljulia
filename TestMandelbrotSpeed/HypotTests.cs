using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

namespace TestMandelbrotSpeed;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class HypotTests
{
    private int _size;

    private float[]? _valueBuffer;
    private Vector128<float>[]? _valueVectorBuffer;
    private Vector128<float>[]? _resultVectorBuffer;
    
    [GlobalSetup]
    public void Setup()
    {
        var rand = new Random(6769420);

        _size = 640 * 640;

        _valueBuffer = new float[_size];
        _valueVectorBuffer = new Vector128<float>[_size / Vector128<float>.Count];
        _resultVectorBuffer = new Vector128<float>[_size / Vector128<float>.Count];
        
        // Include [-1, 1] and wild numbers outside it to test the reciprocal range-reduction branch
        for (int i = 0; i < _size; i++)
        {
            _valueBuffer[i] = (float)(rand.NextDouble() * 20.0 - 10.0); 
        }
        
        // For the vectors
        for (int i = 0; i < _valueVectorBuffer!.Length; i++)
        {
            _valueVectorBuffer[i] = Vector128.Create(
                _valueBuffer![i],
                _valueBuffer![i + 1],
                _valueBuffer![i + 2],
                _valueBuffer![i + 3]
            );
        }
    }
    
    [GlobalCleanup]
    public void Cleanup()
    {
        _valueBuffer = null;
        _valueVectorBuffer = null;
        _resultVectorBuffer = null;
    }
    
    [Benchmark(Baseline = true)]
    public void VanillaHypot()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = Vector128.Hypot(_valueVectorBuffer![i], _valueVectorBuffer![i] + Vector128<float>.One);
        }
    }
    
    [Benchmark]
    public void ManualHypot()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            var x = _valueVectorBuffer![i];
            var y = x + Vector128<float>.One;

            _resultVectorBuffer![i] = Vector128.Sqrt(Vector128.FusedMultiplyAdd(x, x, y * y));
        }
    }
}