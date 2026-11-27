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
    public Vector128<float> ManualLog(Vector128<float> x)
    {
        // Float manipulation constants
        var undefinedErrProtection = Vector128.Create(1e-6f);
        var exponentMask = Vector128.Create(0xFF); // 255
        var mantissaMask = Vector128.Create(0x7FFFFF); // 2^23 - 1 (8,388,607)
        var mantissaExpLimit = Vector128.Create(0x3F800000); // 1,065,353,216 (almost 2^30); forces exponent
                                                             // component to 127
        var debiasExponent = Vector128.Create(127);
        
        // Coeffs.
        var deg5 = Vector128.Create(0.031104017f);
        var deg4 = Vector128.Create(-0.28873995f);
        var deg3 = Vector128.Create(1.1306262f);
        var deg2 = Vector128.Create(-2.4612222f);
        var deg1 = Vector128.Create(3.529305f);
        var deg0 = Vector128.Create(-1.9410645f);
        
        // Other constants
        var logOf2 = Vector128.Create(0.6931471805599453f);
        var one = Vector128<float>.One;
        var negativeOne = Vector128.Create(-1f);
        
        
        
        x += undefinedErrProtection;
        
        // We can express the log as log(x) = log(mantissa * 2^exponent) because of how floats are defined under
        // the hood
        // This cleanly resolves to log(x) = log(mantissa) + exponent * log(2)
        // No need to extract sign because a log is only positive
        var intVerOfFloat = x.As<float, int>();
        var exponentInt = ((intVerOfFloat >> 23) & exponentMask) - debiasExponent;
        var mantissaInt = (intVerOfFloat & mantissaMask) | mantissaExpLimit;

        var exponent = Vector128.ConvertToSingle(exponentInt);
        var mantissa = mantissaInt.As<int, float>(); // This is because the "int" is actually the actual bits
                                                             // for a float
        
        // log(mantissa)
        var logMantissa = Vector128.FusedMultiplyAdd(deg5, mantissa, deg4);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg3);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg2);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg1);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg0);
        
        // Check sign
        var sign = Vector128.CopySign(one, x);
        return Vector128.ConditionalSelect(
            Vector128.Equals(sign, negativeOne),
            undefinedErrProtection,
            Vector128.FusedMultiplyAdd(exponent, logOf2, logMantissa)
        );
    }
    
    /*
     *
     * // Degree 4 approximation of f(x) = log(x)
       // on interval [ 1, 2 ]
       // p(x)=(((-5.6571768e-2*x+4.4717861e-1)*x-1.46994)*x+2.821172)*x-1.7417781
       // Estimated max error: 6.0714095e-5
       float f(float x)
       {
           float u = -0.056571767f;
           u = u * x + 0.4471786f;
           u = u * x + -1.4699399f;
           u = u * x + 2.821172f;
           return u * x + -1.7417781f;
       }
     */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector128<float> ManualLogBareMinimum(Vector128<float> x)
    {
        // Float manipulation constants
        var undefinedErrProtection = Vector128.Create(1e-6f);
        var exponentMask = Vector128.Create(0xFF); // 255
        var mantissaMask = Vector128.Create(0x7FFFFF); // 2^23 - 1 (8,388,607)
        var mantissaExpLimit = Vector128.Create(0x3F800000); // 1,065,353,216 (almost 2^30); forces exponent
                                                             // component to 127
        var debiasExponent = Vector128.Create(127);
        
        // Coeffs.
        var deg4 = Vector128.Create(-0.056571767f);
        var deg3 = Vector128.Create(0.4471786f);
        var deg2 = Vector128.Create(-1.4699399f);
        var deg1 = Vector128.Create(2.821172f);
        var deg0 = Vector128.Create(-1.7417781f);
        
        // Other constants
        var logOf2 = Vector128.Create(0.6931471805599453f);
        var one = Vector128<float>.One;
        var negativeOne = Vector128.Create(-1f);
        
        x += undefinedErrProtection;
        
        // We can express the log as log(x) = log(mantissa * 2^exponent) because of how floats are defined under
        // the hood
        // This cleanly resolves to log(x) = log(mantissa) + exponent * log(2)
        // No need to extract sign because a log is only positive
        var intVerOfFloat = x.As<float, int>();
        var exponentInt = ((intVerOfFloat >> 23) & exponentMask) - debiasExponent;
        var mantissaInt = (intVerOfFloat & mantissaMask) | mantissaExpLimit;

        var exponent = Vector128.ConvertToSingle(exponentInt);
        var mantissa = mantissaInt.As<int, float>(); // This is because the "int" is actually the actual bits
                                                             // for a float
        
        // log(mantissa)
        var logMantissa = Vector128.FusedMultiplyAdd(deg4, mantissa, deg3);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg2);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg1);
        logMantissa = Vector128.FusedMultiplyAdd(logMantissa, mantissa, deg0);
        
        // Check sign
        var sign = Vector128.CopySign(one, x);
        return Vector128.ConditionalSelect(
            Vector128.Equals(sign, negativeOne),
            undefinedErrProtection,
            Vector128.FusedMultiplyAdd(exponent, logOf2, logMantissa)
        );
    }

    // Why the need to make a manual one? The official implementation uses 10 coefficients to approximate ln()
    // https://github.com/dotnet/dotnet/blob/b0f34d51fccc69fd334253924abd8d6853fad7aa/src/runtime/src/libraries/System.Private.CoreLib/src/System/Runtime/Intrinsics/VectorMath.cs#L1037
    // No need to manually make exp(x) because the official implementation uses 6 coefficients which is more than enough
    // https://github.com/dotnet/dotnet/blob/b0f34d51fccc69fd334253924abd8d6853fad7aa/src/runtime/src/libraries/System.Private.CoreLib/src/System/Runtime/Intrinsics/VectorMath.cs#L475
    [Benchmark(Baseline = true)]
    public void VanillaLog()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = Vector128.Log(_valueVectorBuffer![i]);
        }
    }
    
    [Benchmark]
    public void ManualLog()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = ManualLog(_valueVectorBuffer![i]);
        }
    }
    
    [Benchmark]
    public void ManualLogMinimal()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = ManualLogBareMinimum(_valueVectorBuffer![i]);
        }
    }
}