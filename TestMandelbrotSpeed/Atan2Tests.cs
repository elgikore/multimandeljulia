using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

namespace TestMandelbrotSpeed;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class Atan2Tests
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
        var deg12 = Vector128.Create(-2.3619968e-13f);
        var deg11 = Vector128.Create(-0.011719136f);
        var deg10 = Vector128.Create(6.3198096e-13f);
        var deg9 = Vector128.Create(0.052647352f);
        var deg8 = Vector128.Create(-6.2509806e-13f);
        var deg7 = Vector128.Create(-0.11642648f);
        var deg6 = Vector128.Create(2.7981892e-13f);
        var deg5 = Vector128.Create(0.19354038f);
        var deg4 = Vector128.Create(-5.5273569e-14f);
        var deg3 = Vector128.Create(-0.33262283f);
        var deg2 = Vector128.Create(3.863787e-15f);
        var deg1 = Vector128.Create(0.99997723f);
        var deg0 = Vector128.Create(-4.174095e-17f);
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
        
        var approxResult = Vector128.FusedMultiplyAdd(deg12, theta, deg11);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg10);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg9);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg8);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg7);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg6);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg5);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg4);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg3);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg2);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg1);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, theta, deg0);
        
        var signedHalfPi = Vector128.CopySign(halfPi, value);

        return Vector128.ConditionalSelect(
            needsReciprocal, 
            signedHalfPi - approxResult, // Signum(value) * pi/2 - [result of atan(1 / value)]
            approxResult // atan(value) (not a reciprocal)
            );
    }
    
    
    /*
        From lolremez:
        
        // Degree 9 approximation of f(x) = atan(x)
        // on interval [ -1, 1 ]
        // p(x)=((((((((2.0845114e-2*x-1.1954537e-68)*x-8.5156351e-2)*x+1.172022e-68)*x+1.8015929e-1)*x-3.0571327e-69)
        *x-3.3030479e-1)*x+1.9045014e-70)*x+9.9986633e-1)*x-7.2190982e-73
        // Estimated max error: 1.1438542e-5
        float f(float x)
        {
            float u = 0.020845113f;
            u = u * x + -0f;
            u = u * x + -0.085156351f;
            u = u * x + 0f;
            u = u * x + 0.1801593f;
            u = u * x + -0f;
            u = u * x + -0.33030477f;
            u = u * x + 0f;
            u = u * x + 0.99986631f;
            return u * x + -0f;
        }
        
        e^-5 error is tolerable because zoom already breaks at 10^-5 anyway so it just blends with the float noise.
        
        since most of it is 0s so:
        (assume all coeffs are 1 for simplicity)
        1. x^1 + x^2 + x^3 + x^4 + x^5 + x^6 + x^7 + x^8 + x^9 
        
        Since every even numbered exponent is effectively zero:
        2. x^1 + x^3 + x^5 + x^7 + x^9
        
        Replace with actual coeffs.
        C_9 = 0.020845113f;
        C_7 = -0.085156351f;
        C_5 = 0.1801593f;
        C_3 = -0.33030477f;
        C_1 = 0.99986631f;
        
        3. (C_1 x^1) + (C_3 x^3) + (C_5 x^5) + (C_7 x^7) + (C_9 x^9)
        
        Factor out:
        3. x * ((C_1) + (C_3 x^2) + (C_5 x^4) + (C_7 x^6) + (C_9 x^8))
        
        Express even exponents as multiples of two i.e. x^4 => (x^2)^2
        4. Let u = x^2
        5. x * ((C_1) + (C_3 u) + (C_5 u^2) + (C_7 u^3) + (C_9 u^4)) [Standard algebra form]
        
        So the process becomes:
        u = value^2
        => repeated multiply for u for non-zero coeff. (in x-land, this is like treating x^2 + x^4 + x^6 + x^8 
            as non-zeros) -- standard algebra form is reduced to nested multiply/add
        => multiply by value to rescale back
     */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector128<float> ManualAtanAggressiveOptimization(Vector128<float> value)
    {
        // Coeffs.
        var deg9 = Vector128.Create(0.020845113f);
        var deg7 = Vector128.Create(-0.085156351f);
        var deg5 = Vector128.Create(0.1801593f);
        var deg3 = Vector128.Create(-0.33030477f);
        var deg1 = Vector128.Create(0.99986631f);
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
        
        // u = x^2
        var thetaSquared = theta * theta;
        
        // ((C_1) + (C_3 u) + (C_5 u^2) + (C_7 u^3) + (C_9 u^4)) but in nested form
        var approxResult = Vector128.FusedMultiplyAdd(deg9, thetaSquared, deg7);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, thetaSquared, deg5);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, thetaSquared, deg3);
        approxResult = Vector128.FusedMultiplyAdd(approxResult, thetaSquared, deg1);
        
        // Last x multiply (the x * ... part)
        approxResult *= theta;
        
        var signedHalfPi = Vector128.CopySign(halfPi, value);

        return Vector128.ConditionalSelect(
            needsReciprocal, 
            signedHalfPi - approxResult, // Signum(value) * pi/2 - [result of atan(1 / value)]
            approxResult // atan(value) (not a reciprocal)
            );
    }
    
    // float atan2(vec2 theta) {
    //     const float HALF_PI = PI / 2.0;
    //
    //     float signX = signum(theta.x);
    //     float signY = signum(theta.y);
    //
    //     if (signX == 0 && signY == 0) return 0; // Technically undefined
    //
    //     float baseAtan = atan(theta.y / theta.x);
    //
    //     if (signX == 1) return baseAtan; // Quadrant I or IV
    //     else if (signX == -1) {
    //         return baseAtan += (signY >= 0) ? PI : -PI; // Quadrant II (+) or Quadrant IV (-)
    //     } else { // x == 0
    //         return (signY == 1) ? HALF_PI : -HALF_PI; // y == 0 case already handled earlier
    //     }
    // }

    public Vector128<float> ManualAtan2(Vector128<float> y, Vector128<float> x)
    {
        // Constants
        var halfPi = Vector128.Create(MathF.PI * 0.5f);
        var pi = Vector128.Create(MathF.PI);
        var negativePi = Vector128.Create(-MathF.PI);
        var one = Vector128<float>.One;
        var negativeOne = Vector128.Create(-1.0f);
        var zero = Vector128<float>.Zero;
        var divisionByZeroProtection = Vector128.Create(1e-6f);
        
        // Sign (+1 or -1)
        var signX = Vector128.CopySign(one, x);
        var signY = Vector128.CopySign(one, y);
        
        // Prevent division by zero
        var handeledX = Vector128.ConditionalSelect(
            Vector128.Equals(x, zero), divisionByZeroProtection, x);
        
        var baseAtan = ManualAtanAggressiveOptimization(y / handeledX);
        
        // else if (signX == -1) { return baseAtan += (signY >= 0) ? PI : -PI; }
        var negativeXResult = Vector128.ConditionalSelect(
            Vector128.GreaterThanOrEqual(signY, zero),
            baseAtan + pi,
            baseAtan + negativePi
        );

        // else { // x == 0 => return (signY == 1) ? HALF_PI : -HALF_PI; }
        var axisResult = Vector128.ConditionalSelect(
            Vector128.Equals(signY, one),
            halfPi,
            Vector128.ConditionalSelect(
                Vector128.Equals(signY, negativePi), 
                -halfPi, 
                zero)
        );

        // Main if/else
        var result = Vector128.ConditionalSelect(
            Vector128.Equals(signX, one),
            baseAtan,
            Vector128.ConditionalSelect(
                Vector128.Equals(signX, negativeOne),
                negativeXResult,
                axisResult
            )
        );

        // if (signX == 0 && signY == 0) return 0;
        var bothZero = Vector128.Equals(signX, zero) & Vector128.Equals(signY, zero);
        
        return Vector128.ConditionalSelect(bothZero, zero, result);
    }
    
    
    [Benchmark]
    public void ManualVectorizeAtan()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = ManualAtan(_valueVectorBuffer![i]);
        }
    }
    
    [Benchmark]
    public void ManualAtanAggressiveOptimization()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = ManualAtanAggressiveOptimization(_valueVectorBuffer![i]);
        }
    }
    
    [Benchmark]
    public void ManualAtan2()
    {
        for (int i = 0; i < _resultVectorBuffer!.Length; i++)
        {
            _resultVectorBuffer![i] = ManualAtan2(_valueVectorBuffer![i], _valueVectorBuffer![i] + Vector128<float>.One);
        }
    }
}