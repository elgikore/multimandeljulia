using System;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace JuliaSetTest;

public static class CustomMath
{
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
    public static Vector128<float> Atan(Vector128<float> value)
    {
        // Coeffs.
        var deg9 = Vector128.Create(0.020845113f);
        var deg7 = Vector128.Create(-0.085156351f);
        var deg5 = Vector128.Create(0.1801593f);
        var deg3 = Vector128.Create(-0.33030477f);
        var deg1 = Vector128.Create(0.99986631f);
        var one = Vector128<float>.One;
        var halfPi = Vector128.Create(MathF.PI * 0.5f);
        
        // Anything other than [-1, 1] would utilize the reciprocal identity
        // atan(x) + atan(1/x) = pi/2
        // Basically:
        // \atan(x) = Signum(value) * pi/2 - atan(1 / value)
        // this works because as numbers are > 1 or < 1, the denominator naturally pulls them to 0 i.e. x = 2 ->
        // 1 / 2 = 0.5 making it inside the approximated polynomial
        var needsReciprocal = Vector128.GreaterThan(Vector128.Abs(value), one);
        
        // If needsReciprocal is true, use 1/x, else keep x
        var theta = Vector128.ConditionalSelect(
            needsReciprocal, 
            one / value, 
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
    
    public static Vector128<float> Atan2(Vector128<float> y, Vector128<float> x)
    {
        // Constants
        var pi = Vector128.Create(MathF.PI);
        var zero = Vector128<float>.Zero;
        var divisionByZeroProtection = Vector128.Create(1e-6f);
        
        // Prevent division by zero by directly adding without a condition
        // Since we never hit zero because of epsilon, no need to handle x == 0 cases -- speed tradeoff
        // Need speed than precision because it gets evaluated hundreds to thousands of times in the hot loop
        // And plus at zoom 10-6, the "epsilon errors" just blend in the float noise anyway
        x += divisionByZeroProtection;
        
        var vanillaAtan = Atan(y / x);
        
        // Precalculate booleans
        var xLessThanZero = Vector128.LessThan(x, zero);
        var yGreaterThanOrEqualZero = Vector128.GreaterThanOrEqual(y, zero);

        // Use original x for handling so that it would be at least a bit more correct
        // 2nd quadrant handling
        vanillaAtan = Vector128.ConditionalSelect(
            xLessThanZero & yGreaterThanOrEqualZero,
            vanillaAtan + pi,
            vanillaAtan // 4th quadrant
        );
        
        // 3rd quadrant handling
        vanillaAtan = Vector128.ConditionalSelect(
            xLessThanZero & ~yGreaterThanOrEqualZero, // !( >= ) is the same as <
            vanillaAtan - pi,
            vanillaAtan // 1st quadrant
        );

        return vanillaAtan;
    }
}