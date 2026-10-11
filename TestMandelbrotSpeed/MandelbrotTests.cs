using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

namespace TestMandelbrotSpeed;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class MandelbrotTests
{
    // Micro-optimizations does matter in this case because the escape time algo. has a worst-time complexity
    // of O(W * H * MaxIterations) (cubic-like complexity), assuming all of them reach MaxIterations completely
    
    private float _offsetX;
    private float _offsetY;
    private float _zoom;
    private int _size;
    private int[]? _iterationBuffer;
    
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
    }
    
    [GlobalCleanup]
    public void Cleanup()
    {
        _iterationBuffer = null;
    }

    [Benchmark(Baseline = true)]
    public unsafe void MandelbrotVanilla()
    {
        float centerX =  0.0f + _offsetX; 
        float centerY =  0.0f - _offsetY;

        float halfWidth  = (2.5f / MathF.Pow(10, _zoom)) * 0.5f;
        float halfHeight = (2.5f / MathF.Pow(10, _zoom)) * 0.5f;

        float xMin = centerX - halfWidth;
        float xMax = centerX + halfWidth;
        float yMin = centerY - halfHeight;
        float yMax = centerY + halfHeight;
        int height = _size;
        int width = _size;
        
        Parallel.For((long)0, height, py =>
        {
            float im = yMin + ((float)py / height) * (yMax - yMin);

            for (int px = 0; px < width; px++)
            {
                float re = xMin + ((float)px / width) * (xMax - xMin);

                float zRe = 0;
                float zIm = 0;
                float cRe = re;
                float cIm = im;

                int iteration = 0;

                while (zRe * zRe + zIm * zIm <= 4 && iteration < MaxIterations)
                {
                    float zReNext = (zRe * zRe) - (zIm * zIm) + cRe;
                    zIm = 2.0f * zRe * zIm + cIm;
                    zRe = zReNext;
                    iteration++;
                }

                fixed (int* buffer = _iterationBuffer)
                {
                    int stride = _size; // Assume this is the stride as we are doing an iteration buffer
                    buffer[(int)py * stride + px] = iteration;
                }
            }
        });
    }
    
    [Benchmark]
    public unsafe void MandelbrotSomePrecalculated()
    {
        float centerX =  0.0f + _offsetX; 
        float centerY =  0.0f - _offsetY;

        float halfWidth  = (2.5f / MathF.Pow(10, _zoom)) * 0.5f;
        float halfHeight = (2.5f / MathF.Pow(10, _zoom)) * 0.5f;

        float xMin = centerX - halfWidth;
        float xMax = centerX + halfWidth;
        float yMin = centerY - halfHeight;
        float yMax = centerY + halfHeight;
        
        int height = _size;
        int width = _size;
        
        // Precalculate
        float invHeight = 1f / height;
        float invWidth = 1f / width;
        
        // (py * invHeight) * yDelta -> py * invHeightTimesYDelta (by simplification)
        float invHeightTimesYDelta = invHeight * (yMax - yMin);
        float invWidthTimesXDelta = invWidth * (xMax - xMin);
        
        Parallel.For((long)0, height, py =>
        {
            float im = yMin + (py * invHeightTimesYDelta);

            for (int px = 0; px < width; px++)
            {
                float re = xMin + (px * invWidthTimesXDelta);

                float zRe = 0;
                float zIm = 0;
                float cRe = re;
                float cIm = im;

                int iteration = 0;

                while (zRe * zRe + zIm * zIm <= 4 && iteration < MaxIterations)
                {
                    float zReNext = (zRe * zRe) - (zIm * zIm) + cRe;
                    zIm = 2.0f * zRe * zIm + cIm;
                    zRe = zReNext;
                    iteration++;
                }

                fixed (int* buffer = _iterationBuffer)
                {
                    int stride = _size; // Assume this is the stride as we are doing an iteration buffer
                    buffer[(int)py * stride + px] = iteration;
                }
            }
        });
    }
    
    [Benchmark]
    public unsafe void MandelbrotSomePrecalculatedWithFma()
    {
        float centerX =  0.0f + _offsetX; 
        float centerY =  0.0f - _offsetY;

        float halfWidth  = (2.5f / MathF.Pow(10, _zoom)) * 0.5f;
        float halfHeight = (2.5f / MathF.Pow(10, _zoom)) * 0.5f;

        float xMin = centerX - halfWidth;
        float xMax = centerX + halfWidth;
        float yMin = centerY - halfHeight;
        float yMax = centerY + halfHeight;
        
        int height = _size;
        int width = _size;
        
        // Precalculate
        float invHeight = 1f / height;
        float invWidth = 1f / width;
        
        // (py * invHeight) * yDelta -> py * invHeightTimesYDelta (by simplification)
        float invHeightTimesYDelta = invHeight * (yMax - yMin);
        float invWidthTimesXDelta = invWidth * (xMax - xMin);
        
        // Only use FMA in hot loop
        Parallel.For((long)0, height, py =>
        {
            // (py * invHeightTimesYDelta) + yMin
            float im = MathF.FusedMultiplyAdd(py, invHeightTimesYDelta, yMin);
                

            for (int px = 0; px < width; px++)
            {
                // (px * invWidthTimesXDelta) + xMin
                float re = MathF.FusedMultiplyAdd(px, invWidthTimesXDelta, xMin);

                float zRe = 0;
                float zIm = 0;
                float cRe = re;
                float cIm = im;

                int iteration = 0;

                // zRe * zRe + zIm * zIm -> (zRe * zRe) + C [where C = zIm * zIm]
                while (MathF.FusedMultiplyAdd(zRe, zRe, zIm * zIm) <= 4 && iteration < MaxIterations)
                {
                    // zReNext:
                    // (zRe * zRe) - (zIm * zIm) + cRe ->
                    // (zRe * zRe) + (-zIm * zIm) + cRe ->
                    // (zRe * zRe) + FMA(-zIm, zIm, cRe) ->
                    // FMA(zRe, zRe, FMA(-zIm, zIm, cRe))
                    
                    // zIm:
                    // 2.0f * zRe * zIm + cIm -> FMA(2.0f * zRe, zIm, cIm)
                    
                    float zReNext = MathF.FusedMultiplyAdd(zRe, zRe,
                        MathF.FusedMultiplyAdd(-zIm, zIm, cRe));
                    
                    zIm = MathF.FusedMultiplyAdd(2.0f * zRe, zRe, cIm);
                    zRe = zReNext;
                    iteration++;
                }

                fixed (int* buffer = _iterationBuffer)
                {
                    int stride = _size; // Assume this is the stride as we are doing an iteration buffer
                    buffer[(int)py * stride + px] = iteration;
                }
            }
        });
    }
}