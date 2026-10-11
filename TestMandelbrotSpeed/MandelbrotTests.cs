using System.Runtime.Intrinsics;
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
        
        Parallel.For(0L, height, py =>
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
        
        Parallel.For(0L, height, py =>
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
    public unsafe void MandelbrotWithFmaSomePrecalculated()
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
        Parallel.For(0L, height, py =>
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
    
    [Benchmark]
    public unsafe void MandelbrotVectorizedSomePrecalculated()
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
        
        // Only create necessary vectors for the hot loop
        // (py * invHeight) * yDelta -> py * invHeightTimesYDelta (by simplification)
        var bailoutScalar = Vector128.Create(4f);
        var oneScalar = Vector128<int>.One; // For iterations
        var twoScalar = Vector128.Create(2f); // For zIm update
        var yMinScalar = Vector128.Create(yMin);
        var xMinScalar = Vector128.Create(yMax);
        var invHeightTimesYDelta = Vector128.Create(invHeight * (yMax - yMin));
        var invWidthTimesXDelta = Vector128.Create(invWidth * (xMax - xMin));
        
        Parallel.For(0L, height, py =>
        {
            var pyScalar = Vector128.Create((float)py);
            var im = yMinScalar + (pyScalar * invHeightTimesYDelta);

            // Assume resolutions are:
            // 144 (Fast Res.), 256 (Default), 512 (2x), 640 (HQ), 1024 (4x) 
            // Since Vector128<float>.Count is 4 and all resolutions are divisible by 4, no need for edge case loop
            for (int px = 0; px < width; px += Vector128<float>.Count)
            {
                var pxScalar = Vector128.Create((float)px);
                var re = xMinScalar + (pxScalar * invWidthTimesXDelta);

                var zRe = Vector128<float>.Zero;
                var zIm = Vector128<float>.Zero;
                var cRe = re;
                var cIm = im;
                var iterationVector = Vector128<int>.Zero;

                for (int i = 0; i < MaxIterations; i++)
                {
                    var magSquared= zRe * zRe + zIm * zIm; 
                    var completedMask = Vector128.LessThanOrEqual(magSquared, bailoutScalar);
                    
                    if (completedMask == Vector128<float>.Zero) break;

                    // Bitwise AND so that we only update the elements that need it 
                    iterationVector += oneScalar & completedMask.AsInt32();
                    
                    // Actual calc.
                    var zReNext = (zRe * zRe) - (zIm * zIm) + cRe;
                    zIm = twoScalar * zRe * zIm + cIm;
                    zRe = zReNext;
                }
                
                fixed (int* buffer = _iterationBuffer)
                {
                    int stride = _size; // Assume this is the stride as we are doing an iteration buffer
                    int rowIdxOffset = (int)py * stride + px;
                    
                    buffer[rowIdxOffset] = iterationVector.GetElement(0);
                    buffer[rowIdxOffset + 1] = iterationVector.GetElement(1);
                    buffer[rowIdxOffset + 2] = iterationVector.GetElement(2);
                    buffer[rowIdxOffset + 3] = iterationVector.GetElement(3);
                }
            }
        });
    }
    
    [Benchmark]
    public unsafe void MandelbrotVectorizedWithFmaSomePrecalculated()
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
        
        // Only create necessary vectors for the hot loop
        // (py * invHeight) * yDelta -> py * invHeightTimesYDelta (by simplification)
        var bailoutScalar = Vector128.Create(4f);
        var oneScalar = Vector128<int>.One; // For iterations
        var twoScalar = Vector128.Create(2f); // For zIm update
        var yMinScalar = Vector128.Create(yMin);
        var xMinScalar = Vector128.Create(yMax);
        var invHeightTimesYDelta = Vector128.Create(invHeight * (yMax - yMin));
        var invWidthTimesXDelta = Vector128.Create(invWidth * (xMax - xMin));
        
        // Only use FMA in hot loop
        Parallel.For(0L, height, py =>
        {
            var pyScalar = Vector128.Create((float)py);
            
            // (py * invHeightTimesYDelta) + yMin
            var im = Vector128.FusedMultiplyAdd(pyScalar, invHeightTimesYDelta, yMinScalar);

            // Assume resolutions are:
            // 144 (Fast Res.), 256 (Default), 512 (2x), 640 (HQ), 1024 (4x) 
            // Since Vector128<float>.Count is 4 and all resolutions are divisible by 4, no need for edge case loop
            for (int px = 0; px < width; px += Vector128<float>.Count)
            {
                var pxScalar = Vector128.Create((float)px);
                
                // (px * invWidthTimesXDelta) + xMin
                var re = Vector128.FusedMultiplyAdd(pxScalar, invWidthTimesXDelta, xMinScalar);

                var zRe = Vector128<float>.Zero;
                var zIm = Vector128<float>.Zero;
                var cRe = re;
                var cIm = im;
                var iterationVector = Vector128<int>.Zero;

                for (int i = 0; i < MaxIterations; i++)
                {
                    // zRe * zRe + zIm * zIm -> (zRe * zRe) + C [where C = zIm * zIm]
                    var magSquared = Vector128.FusedMultiplyAdd(zRe, zRe,  zIm * zIm); 
                    var completedMask = Vector128.LessThanOrEqual(magSquared, bailoutScalar);
                    
                    if (completedMask == Vector128<float>.Zero) break;
                    
                    // Bitwise AND so that we only update the elements that need it 
                    iterationVector += oneScalar & completedMask.AsInt32();
                    
                    // Actual calc.
                    // zReNext:
                    // (zRe * zRe) - (zIm * zIm) + cRe ->
                    // (zRe * zRe) + (-zIm * zIm) + cRe ->
                    // (zRe * zRe) + FMA(-zIm, zIm, cRe) ->
                    // FMA(zRe, zRe, FMA(-zIm, zIm, cRe))
                    
                    // zIm:
                    // 2.0f * zRe * zIm + cIm -> FMA(2.0f * zRe, zIm, cIm)
                    var zReNext = Vector128.FusedMultiplyAdd(zRe, zRe,
                        Vector128.FusedMultiplyAdd(-zIm, zIm, cRe));

                    zIm = Vector128.FusedMultiplyAdd(twoScalar * zRe, zIm, cIm);
                    zRe = zReNext;
                }
                
                fixed (int* buffer = _iterationBuffer)
                {
                    int stride = _size; // Assume this is the stride as we are doing an iteration buffer
                    int rowIdxOffset = (int)py * stride + px;
                    
                    buffer[rowIdxOffset] = iterationVector.GetElement(0);
                    buffer[rowIdxOffset + 1] = iterationVector.GetElement(1);
                    buffer[rowIdxOffset + 2] = iterationVector.GetElement(2);
                    buffer[rowIdxOffset + 3] = iterationVector.GetElement(3);
                }
            }
        });
    }
}