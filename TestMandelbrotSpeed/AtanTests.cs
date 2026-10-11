using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

namespace TestMandelbrotSpeed;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class AtanTests
{
    private int _size;

    private float[]? _valueBuffer;
    private float[]? _resultBuffer;
    private Vector128<float>[]? _valueVectorBuffer;
    private Vector128<float>[]? _resultVectorBuffer;
    
    [GlobalSetup]
    public void Setup()
    {
        var rand = new Random(6769420);

        _size = 640 * 640;

        _valueBuffer = new float[_size];
        _resultBuffer = new float[_size];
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
        _resultBuffer = null;
        _valueVectorBuffer = null;
        _resultVectorBuffer = null;
    }
    
    
    [Benchmark(Baseline = true)]
    public void MathFAtan()
    {
        for (int i = 0; i < _resultBuffer!.Length; i++)
        {
            _resultBuffer![i] = MathF.Atan(_valueBuffer![i]);
        }
    }
    
    [Benchmark]
    public void MathFVectorAtan()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            var valueVec = _valueVectorBuffer![i];
            
            _resultVectorBuffer![i] = Vector128.Create(
                MathF.Atan(valueVec.GetElement(0)),
                MathF.Atan(valueVec.GetElement(1)),
                MathF.Atan(valueVec.GetElement(2)),
                MathF.Atan(valueVec.GetElement(3))
            );
        }
    }
    
    /*
     * From lolremez:
     * // Degree 12 approximation of f(x) = atan(x)
       // on interval [ -1, 1 ]
       // p(x)=(((((((((((-2.3619969e-13*x-1.1719135e-2)*x+6.3198095e-13)*x+5.2647351e-2)*x-6.2509808e-13)*x-1.1642648
       e-1)*x+2.7981891e-13)*x+1.9354038e-1)*x-5.5273567e-14)*x-3.3262283e-1)*x+3.8637871e-15)*x+9.9997722e-1)*
       x-4.174095e-17
       // Estimated max error: 1.6623601e-6
     * float f(float x)
       {
           float u = -2.3619968e-13f;
           
           u = u * x + -0.011719136f;
           u = u * x + 6.3198096e-13f;
           u = u * x + 0.052647352f;
           u = u * x + -6.2509806e-13f;
           u = u * x + -0.11642648f;
           u = u * x + 2.7981892e-13f;
           u = u * x + 0.19354038f;
           u = u * x + -5.5273569e-14f;
           u = u * x + -0.33262283f;
           u = u * x + 3.863787e-15f;
           u = u * x + 0.99997723f;
           return u * x + -4.174095e-17f;
       }
     * 
     */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector128<float> ManualAtan(Vector128<float> value)
    {
        // Coeffs.
        var coeffInit = Vector128.Create(-2.3619968e-13f);
        var deg1 = Vector128.Create(-0.011719136f);
        var deg2 = Vector128.Create(6.3198096e-13f);
        var deg3 = Vector128.Create(0.052647352f);
        var deg4 = Vector128.Create(-6.2509806e-13f);
        var deg5 = Vector128.Create(-0.11642648f);
        var deg6 = Vector128.Create(2.7981892e-13f);
        var deg7 = Vector128.Create(0.19354038f);
        var deg8 = Vector128.Create(-5.5273569e-14f);
        var deg9 = Vector128.Create(-0.33262283f);
        var deg10 = Vector128.Create(3.863787e-15f);
        var deg11 = Vector128.Create(0.99997723f);
        var deg12 = Vector128.Create(-4.174095e-17f);
        var one = Vector128<float>.One;
        var halfPi = Vector128.Create(MathF.PI * 0.5f);
        
        // Anything other than [-1, 1] would be used the reciprocal identity
        // atan(x) + atan(1/x) = pi/2
        // Basically:
        // \atan(x) = Signum(value) * pi/2 - atan(1 / value)
        // this works because as numbers are > 1 or < 1, the denominator naturally pulls them to 0 i.e. x = 2 ->
        // 1 / 2 = 0.5 making it inside the approximated polynomial
        var absValue = Vector128.Abs(value);
        var needsReciprocal = Vector128.GreaterThan(absValue, one);
        
        // If needsReciprocal is true, use 1/x, else keep x
        var theta = Vector128.ConditionalSelect(
            needsReciprocal, 
            Vector128.Divide(one, value), 
            value
        );
        
        var approxResult = Vector128.FusedMultiplyAdd(coeffInit, theta, deg1);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg2);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg3);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg4);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg5);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg6);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg7);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg8);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg9);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg10);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg11);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg12);
        
        var signedHalfPi = Vector128.CopySign(halfPi, value);

        return Vector128.ConditionalSelect(
            needsReciprocal, 
            signedHalfPi - approxResult, // Signum(value) * pi/2 - [result of atan(1 / value)]
            approxResult // atan(value) (not a reciprocal)
            );
    }
    
    
    [Benchmark]
    public void ManualVectorizeAtan()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = ManualAtan(_valueVectorBuffer![i]);
        }
    }
}