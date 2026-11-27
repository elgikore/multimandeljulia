using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Order;
using JuliaSetTest;

namespace TestMandelbrotSpeed;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
[EventPipeProfiler(EventPipeProfile.CpuSampling)] // Enables cross-platform profiling
public class GeneralizedMandelbrotTests
{
    // Micro-optimizations does matter in this case because the escape time algo. has a worst-time complexity
    // of O(W * H * MaxIterations) (cubic-like complexity), assuming all of them reach MaxIterations completely
    
    private class FractalContext
    {
        public float OffsetX { get; set; } = 0;
        public float OffsetY { get; set; } = 0;
        public float ZInitRe { get; set; } = 0;
        public float ZInitIm { get; set; } = 0;
        public float CInitRe { get; set; } = 0;
        public float CInitIm { get; set; } = 0;
        public float ZExponentRe { get; set; } = 2;
        public float ZExponentIm { get; set; } = 0;
        public float CExponentRe { get; set; } = 1;
        public float CExponentIm { get; set; } = 0;
        public float AlphaRe { get; set; } = 1;
        public float AlphaIm { get; set; } = 0;
        public float BetaRe { get; set; } = 1;
        public float BetaIm { get; set; } = 0;
        public float GammaRe { get; set; } = 0;
        public float GammaIm { get; set; } = 0;
        
        public float ZReLerpConstToParam { get; set; } = 0;
        public float ZImLerpConstToParam { get; set; } = 0;
        public float CReLerpConstToParam { get; set; } = 1;
        public float CImLerpConstToParam { get; set; } = 1;
        public float ZoomFactor { get; set; } = 0.0f;
        public int MaxIterations { get; set; } = 100;
        public float EscapeThreshold { get; set; } = 4.0f;
        public float CriteriaCoeff { get; set; } = 1;
        
        // Function ptr (manual delegate) because regular delegates do introduce some lag, noticeable in heavier 
        // criteria functions
        public unsafe delegate*<Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>> Criteria { get; set; } = null;
        public float GammaCorrection { get; set; } = 1;
    }
    
    private static class EscapeCriteriaFunctions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector128<float> EuclideanDist(Vector128<float> zRe, Vector128<float> zIm, Vector128<float> cRe, 
            Vector128<float> cIm) => zRe * zRe + zIm * zIm;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector128<float> ManhattanDist(Vector128<float> zRe, Vector128<float> zIm, Vector128<float> cRe, 
            Vector128<float> cIm) => Vector128.Abs(zRe) - Vector128.Abs(zIm);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector128<float> ChebyshevDist(Vector128<float> zRe, Vector128<float> zIm, Vector128<float> cRe, 
            Vector128<float> cIm) => Vector128.Max(Vector128.Abs(zRe), Vector128.Abs(zIm));
    }
    
    private enum EscapeCriteriaName
    {
        Euclidean = 0,
        Manhattan = 1,
        Chebyshev = 2,
    }

    private static unsafe class EscapeCriteria
    {
        private static readonly delegate*<Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>,
            Vector128<float>>[] EscapeCriteriaLookup = InitLookup();

        private static delegate*<Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>, 
            Vector128<float>>[] InitLookup()
        {
            int enumLen = Enum.GetNames<EscapeCriteriaName>().Length;
            
            var lookupInit = new delegate*<Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>,
                Vector128<float>>[enumLen];
            
            lookupInit[(int)EscapeCriteriaName.Euclidean] = &EscapeCriteriaFunctions.EuclideanDist;
            lookupInit[(int)EscapeCriteriaName.Manhattan] = &EscapeCriteriaFunctions.ManhattanDist;
            lookupInit[(int)EscapeCriteriaName.Chebyshev] = &EscapeCriteriaFunctions.ChebyshevDist;
            
            return lookupInit;
        }

        public static delegate*<Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>,
            Vector128<float>> GetFunc(EscapeCriteriaName name) => EscapeCriteriaLookup[(int)name];
    }
    
    private float _offsetX;
    private float _offsetY;
    private float _zoom;
    private int _size;
    private int[]? _iterationBuffer;
    private FractalContext _context = null!;
    
    
    [Params(100, 500, 1000)] 
    public int MaxIterations = 0;

    [GlobalSetup]
    public void Setup()
    {
        _offsetX = -0.75f;
        _offsetY = 0;
        _zoom = 0;
        _size = 640;
        _iterationBuffer = new int[_size * _size];
        _context = new FractalContext();
    }
    
    [GlobalCleanup]
    public void Cleanup()
    {
        _iterationBuffer = null;
    }
    
    [IterationSetup]
    public void IterationSetup()
    {
        _context.MaxIterations = MaxIterations;
    }

    [Benchmark(Baseline = true)]
    public unsafe void MultiMandelJulia()
    {
        var ctx = _context;
        var criteria = (ctx.Criteria == null) 
            ? &EscapeCriteriaFunctions.EuclideanDist : ctx.Criteria;
        
        float centerX =  0.0f + ctx.OffsetX; 
        float centerY =  0.0f - ctx.OffsetY;

        float halfWidth  = (2.5f / MathF.Pow(10, ctx.ZoomFactor)) * 0.5f;
        float halfHeight = (2.5f / MathF.Pow(10, ctx.ZoomFactor)) * 0.5f;

        float xMin = centerX - halfWidth;
        float xMax = centerX + halfWidth;
        float yMin = centerY - halfHeight;
        float yMax = centerY + halfHeight;
        
        int height = _size;
        int width = _size;
        
        // Precalculate
        float invHeight = 1f / height;
        float invWidth = 1f / width;
        
        // Only create necessary vectors for the hot loop
        // (py * invHeight) * yDelta -> py * invHeightTimesYDelta (by simplification)
        var bailoutScalar = Vector128.Create(ctx.EscapeThreshold);
        var oneScalar = Vector128<int>.One; // For iterations
        var yMinScalar = Vector128.Create(yMin);
        var xMinScalar = Vector128.Create(xMin);
        var invHeightTimesYDelta = Vector128.Create(invHeight * (yMax - yMin));
        var invWidthTimesXDelta = Vector128.Create(invWidth * (xMax - xMin));
        var zInitRe = Vector128.Create(ctx.ZInitRe);
        var zInitIm = Vector128.Create(ctx.ZInitIm);
        var cInitRe = Vector128.Create(ctx.CInitRe);
        var cInitIm = Vector128.Create(ctx.CInitIm);
        var zReLerpConstToParam = Vector128.Create(ctx.ZReLerpConstToParam);
        var zImLerpConstToParam = Vector128.Create(ctx.ZImLerpConstToParam);
        var cReLerpConstToParam = Vector128.Create(ctx.CReLerpConstToParam);
        var cImLerpConstToParam = Vector128.Create(ctx.CImLerpConstToParam);
        var criteriaCoeff = Vector128.Create(ctx.CriteriaCoeff);
        var alphaRe = Vector128.Create(ctx.AlphaRe);
        var alphaIm = Vector128.Create(ctx.AlphaIm);
        var betaRe = Vector128.Create(ctx.BetaRe);
        var betaIm = Vector128.Create(ctx.BetaIm);
        var gammaRe = Vector128.Create(ctx.GammaRe);
        var gammaIm = Vector128.Create(ctx.GammaIm);
        var zExponentRe = Vector128.Create(ctx.ZExponentRe);
        var zExponentIm = Vector128.Create(ctx.ZExponentIm);
        var cExponentRe = Vector128.Create(ctx.CExponentRe);
        var cExponentIm = Vector128.Create(ctx.CExponentIm);
        
        // Only use FMA in hot loop
        Parallel.For(0L, height, py =>
        {
            var pyVector = Vector128.Create((float)py);
            
            // (py * invHeightTimesYDelta) + yMin
            var im = Vector128.FusedMultiplyAdd(pyVector, invHeightTimesYDelta, yMinScalar);
            
            // Since Vector128<float>.Count is 4 and all resolutions are divisible by 4, no need for edge case loop
            for (int px = 0; px < width; px += Vector128<float>.Count)
            {
                var pxVector = Vector128.Create(
                    (float)px,
                    px + 1,
                    px + 2,
                    px + 3
                );
                
                // (px * invWidthTimesXDelta) + xMin
                var re = Vector128.FusedMultiplyAdd(pxVector, invWidthTimesXDelta, xMinScalar);

                // NOTES:
                // One lerp slider for all = Simple Mandelbrot (0) to Julia (1)
                //
                // Re (zRe, cRe) and Im (zIm, cIm) slider = Shearing if not (0, 0) [Mandelbrot] or (1, 1) [Julia]
                //
                // All four separate sliders = Hyperplane shearing if not (0, 0, 1, 1) [Mandelbrot] or
                // (1, 1, 0, 0) [Julia]
                
                var zRe = Vector128.Lerp(zInitRe, re, zReLerpConstToParam);
                var zIm = Vector128.Lerp(zInitIm, im, zImLerpConstToParam);
                var cRe = Vector128.Lerp(cInitRe, re, cReLerpConstToParam);
                var cIm = Vector128.Lerp(cInitIm, im, cImLerpConstToParam);
                var iterationVector = Vector128<int>.Zero;

                for (int i = 0; i < ctx.MaxIterations; i++)
                {
                    // This replaces the while loop check
                    var criterionResult = criteriaCoeff * criteria(zRe, zIm, cRe, cIm);
                    var completedMask = Vector128.LessThanOrEqual(criterionResult, bailoutScalar);
                    
                    // If all are zero
                    if (completedMask == Vector128<float>.Zero) break;
                    
                    // Bitwise AND so that we only update the elements that need it 
                    iterationVector += oneScalar & completedMask.AsInt32();
                    
                    // Convert some constants to polar
                    var betaPolar = Vector128.Hypot(betaRe, betaIm);
                    var alphaTheta = CustomMath.Atan2(alphaIm, alphaRe);
                    var betaTheta = CustomMath.Atan2(betaIm, betaRe);
                    var alphaPolar = Vector128.Hypot(alphaRe, alphaIm);
                    
                    // Actual calc.
                    // Convert to polar: r = sqrt(x^2 + y^2), which is basically Vector128.Hypot(x, y)
                    var zPolar = Vector128.Hypot(zRe, zIm);
                    var cPolar = Vector128.Hypot(cRe, cIm);
                    
                    // Convert to angle: theta = atan2(y, x)
                    var zTheta = CustomMath.Atan2(zIm, zRe);
                    var cTheta = CustomMath.Atan2(cIm, cRe);
                    
                    // Magnitude
                    var magnitude1 = Vector128.Exp(
                        Vector128.FusedMultiplyAdd(-zExponentIm, zTheta,
                            Vector128.FusedMultiplyAdd(zExponentRe, CustomMath.Ln(zPolar),
                            CustomMath.Ln(alphaPolar)))
                    );
                    
                    var magnitude2 = Vector128.Exp(
                        Vector128.FusedMultiplyAdd(-cExponentIm, cTheta, 
                            Vector128.FusedMultiplyAdd(cExponentRe, CustomMath.Ln(cPolar), 
                            CustomMath.Ln(betaPolar)))
                    );

                    // Phase
                    // Because of Euler formula, no need to Exp, because when you convert it back to Cartesian form,
                    // the exponent in Exp (Euler), not e also, is the angle
                    // Euler's formula: e^(theta i) = cos(theta) + i sin(theta)
                    var phase1 = Vector128.FusedMultiplyAdd(zExponentIm, CustomMath.Ln(zPolar),
                            Vector128.FusedMultiplyAdd(zExponentRe, zTheta, alphaTheta));
                    
                    var phase2 = Vector128.FusedMultiplyAdd(cExponentIm, CustomMath.Ln(cPolar), 
                            Vector128.FusedMultiplyAdd(cExponentRe, cTheta, betaTheta));
                    
                    // To Cartesian
                    zRe = Vector128.FusedMultiplyAdd(magnitude1, Vector128.Cos(phase1), 
                        Vector128.FusedMultiplyAdd(magnitude2, Vector128.Cos(phase2), gammaRe));
                    
                    zIm = Vector128.FusedMultiplyAdd(magnitude1, Vector128.Sin(phase1), 
                        Vector128.FusedMultiplyAdd(magnitude2, Vector128.Sin(phase2), gammaIm));
                }
                
                int rowIdxOffset = (int)py * width + px;
                
                _iterationBuffer![rowIdxOffset] = iterationVector.GetElement(0);
                _iterationBuffer[rowIdxOffset + 1] = iterationVector.GetElement(1);
                _iterationBuffer[rowIdxOffset + 2] = iterationVector.GetElement(2);
                _iterationBuffer[rowIdxOffset + 3] = iterationVector.GetElement(3);
            }
        });
    }
    
    [Benchmark]
    public unsafe void MultiMandelJuliaSomePrecalculated()
    {
        var ctx = _context;
        var criteria = (ctx.Criteria == null) 
            ? &EscapeCriteriaFunctions.EuclideanDist : ctx.Criteria;
        
        float centerX =  0.0f + ctx.OffsetX; 
        float centerY =  0.0f - ctx.OffsetY;

        float halfWidth  = (2.5f / MathF.Pow(10, ctx.ZoomFactor)) * 0.5f;
        float halfHeight = (2.5f / MathF.Pow(10, ctx.ZoomFactor)) * 0.5f;

        float xMin = centerX - halfWidth;
        float xMax = centerX + halfWidth;
        float yMin = centerY - halfHeight;
        float yMax = centerY + halfHeight;
        
        int height = _size;
        int width = _size;
        
        // Precalculate
        float invHeight = 1f / height;
        float invWidth = 1f / width;
        
        // Only create necessary vectors for the hot loop
        // (py * invHeight) * yDelta -> py * invHeightTimesYDelta (by simplification)
        var bailoutScalar = Vector128.Create(ctx.EscapeThreshold);
        var oneScalar = Vector128<int>.One; // For iterations
        var yMinScalar = Vector128.Create(yMin);
        var xMinScalar = Vector128.Create(xMin);
        var invHeightTimesYDelta = Vector128.Create(invHeight * (yMax - yMin));
        var invWidthTimesXDelta = Vector128.Create(invWidth * (xMax - xMin));
        var zInitRe = Vector128.Create(ctx.ZInitRe);
        var zInitIm = Vector128.Create(ctx.ZInitIm);
        var cInitRe = Vector128.Create(ctx.CInitRe);
        var cInitIm = Vector128.Create(ctx.CInitIm);
        var zReLerpConstToParam = Vector128.Create(ctx.ZReLerpConstToParam);
        var zImLerpConstToParam = Vector128.Create(ctx.ZImLerpConstToParam);
        var cReLerpConstToParam = Vector128.Create(ctx.CReLerpConstToParam);
        var cImLerpConstToParam = Vector128.Create(ctx.CImLerpConstToParam);
        var criteriaCoeff = Vector128.Create(ctx.CriteriaCoeff);
        var alphaRe = Vector128.Create(ctx.AlphaRe);
        var alphaIm = Vector128.Create(ctx.AlphaIm);
        var betaRe = Vector128.Create(ctx.BetaRe);
        var betaIm = Vector128.Create(ctx.BetaIm);
        var gammaRe = Vector128.Create(ctx.GammaRe);
        var gammaIm = Vector128.Create(ctx.GammaIm);
        var zExponentRe = Vector128.Create(ctx.ZExponentRe);
        var zExponentIm = Vector128.Create(ctx.ZExponentIm);
        var cExponentRe = Vector128.Create(ctx.CExponentRe);
        var cExponentIm = Vector128.Create(ctx.CExponentIm);
        
        // Convert some constants to polar
        var betaPolar = Vector128.Hypot(betaRe, betaIm);
        var alphaTheta = CustomMath.Atan2(alphaIm, alphaRe);
        var betaTheta = CustomMath.Atan2(betaIm, betaRe);
        var alphaPolar = Vector128.Hypot(alphaRe, alphaIm);
        
        // Only use FMA in hot loop
        Parallel.For(0L, height, py =>
        {
            var pyVector = Vector128.Create((float)py);
            
            // (py * invHeightTimesYDelta) + yMin
            var im = Vector128.FusedMultiplyAdd(pyVector, invHeightTimesYDelta, yMinScalar);
            
            // Since Vector128<float>.Count is 4 and all resolutions are divisible by 4, no need for edge case loop
            for (int px = 0; px < width; px += Vector128<float>.Count)
            {
                var pxVector = Vector128.Create(
                    (float)px,
                    px + 1,
                    px + 2,
                    px + 3
                );
                
                // (px * invWidthTimesXDelta) + xMin
                var re = Vector128.FusedMultiplyAdd(pxVector, invWidthTimesXDelta, xMinScalar);

                // NOTES:
                // One lerp slider for all = Simple Mandelbrot (0) to Julia (1)
                //
                // Re (zRe, cRe) and Im (zIm, cIm) slider = Shearing if not (0, 0) [Mandelbrot] or (1, 1) [Julia]
                //
                // All four separate sliders = Hyperplane shearing if not (0, 0, 1, 1) [Mandelbrot] or
                // (1, 1, 0, 0) [Julia]
                
                var zRe = Vector128.Lerp(zInitRe, re, zReLerpConstToParam);
                var zIm = Vector128.Lerp(zInitIm, im, zImLerpConstToParam);
                var cRe = Vector128.Lerp(cInitRe, re, cReLerpConstToParam);
                var cIm = Vector128.Lerp(cInitIm, im, cImLerpConstToParam);
                var iterationVector = Vector128<int>.Zero;

                for (int i = 0; i < ctx.MaxIterations; i++)
                {
                    // This replaces the while loop check
                    var criterionResult = criteriaCoeff * criteria(zRe, zIm, cRe, cIm);
                    var completedMask = Vector128.LessThanOrEqual(criterionResult, bailoutScalar);
                    
                    // If all are zero
                    if (completedMask == Vector128<float>.Zero) break;
                    
                    // Bitwise AND so that we only update the elements that need it 
                    iterationVector += oneScalar & completedMask.AsInt32();
                    
                    // Actual calc.
                    // Convert to polar: r = sqrt(x^2 + y^2), which is basically Vector128.Hypot(x, y)
                    var zPolar = Vector128.Hypot(zRe, zIm);
                    var cPolar = Vector128.Hypot(cRe, cIm);
                    
                    // Convert to angle: theta = atan2(y, x)
                    var zTheta = CustomMath.Atan2(zIm, zRe);
                    var cTheta = CustomMath.Atan2(cIm, cRe);
                    
                    // Magnitude
                    var magnitude1 = Vector128.Exp(
                        Vector128.FusedMultiplyAdd(-zExponentIm, zTheta,
                            Vector128.FusedMultiplyAdd(zExponentRe, CustomMath.Ln(zPolar),
                            CustomMath.Ln(alphaPolar)))
                    );
                    
                    var magnitude2 = Vector128.Exp(
                        Vector128.FusedMultiplyAdd(-cExponentIm, cTheta, 
                            Vector128.FusedMultiplyAdd(cExponentRe, CustomMath.Ln(cPolar), 
                            CustomMath.Ln(betaPolar)))
                    );

                    // Phase
                    // Because of Euler formula, no need to Exp, because when you convert it back to Cartesian form,
                    // the exponent in Exp (Euler), not e also, is the angle
                    // Euler's formula: e^(theta i) = cos(theta) + i sin(theta)
                    var phase1 = Vector128.FusedMultiplyAdd(zExponentIm, CustomMath.Ln(zPolar),
                            Vector128.FusedMultiplyAdd(zExponentRe, zTheta, alphaTheta));
                    
                    var phase2 = Vector128.FusedMultiplyAdd(cExponentIm, CustomMath.Ln(cPolar), 
                            Vector128.FusedMultiplyAdd(cExponentRe, cTheta, betaTheta));
                    
                    // To Cartesian
                    zRe = Vector128.FusedMultiplyAdd(magnitude1, Vector128.Cos(phase1), 
                        Vector128.FusedMultiplyAdd(magnitude2, Vector128.Cos(phase2), gammaRe));
                    
                    zIm = Vector128.FusedMultiplyAdd(magnitude1, Vector128.Sin(phase1), 
                        Vector128.FusedMultiplyAdd(magnitude2, Vector128.Sin(phase2), gammaIm));
                }
                
                int rowIdxOffset = (int)py * width + px;
                
                _iterationBuffer![rowIdxOffset] = iterationVector.GetElement(0);
                _iterationBuffer[rowIdxOffset + 1] = iterationVector.GetElement(1);
                _iterationBuffer[rowIdxOffset + 2] = iterationVector.GetElement(2);
                _iterationBuffer[rowIdxOffset + 3] = iterationVector.GetElement(3);
            }
        });
    }
}