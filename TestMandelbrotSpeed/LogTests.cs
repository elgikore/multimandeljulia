using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

namespace TestMandelbrotSpeed;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class LogTests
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
    
    /*
     *
     * // Degree 5 approximation of f(x) = log(x)
       // on interval [ 1, 2 ]
       // p(x)=((((3.1104016e-2*x-2.8873994e-1)*x+1.1306262)*x-2.4612221)*x+3.529305)*x-1.9410644
       // Estimated max error: 8.6911957e-6
       float f(float x)
       {
           float u = 0.031104017f;
           u = u * x + -0.28873995f;
           u = u * x + 1.1306262f;
           u = u * x + -2.4612222f;
           u = u * x + 3.529305f;
           return u * x + -1.9410645f;
       }
     */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ManualLog(Vector128<float> x)
    {
        var undefinedErrProtection = Vector128.Create(1e-6f);
        var signMask = Vector128.Create(0x1); // 1
        var exponentMask = Vector128.Create(0xFF); // 255
        var mantissaMask = Vector128.Create(0x7FFFFF); // 2^23 - 1 (8,388,607)
        
        // Prevent undefined errors
        x += undefinedErrProtection;
        
        // We can express the log as log(x) = log(mantissa * 2^exponent) because of how floats are defined under
        // the hood
        // This cleanly resolves to log(x) = log(mantissa) + exponent * log(2)
        var intVerOfFloat = x.AsInt32();
        var sign = (intVerOfFloat >> 31) & signMask;
        var exponent = (intVerOfFloat >> 23) & exponentMask;
        var mantissa = intVerOfFloat & mantissaMask;
        

    }

    [Benchmark(Baseline = true)]
    public void VanillaLog()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = Vector128.Log(_valueVectorBuffer![i]);
        }
    }
}