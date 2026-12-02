using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace JuliaSetTest;

public partial class MainWindow : Window
{
    private static int _size = 256;
    private static WriteableBitmap _bitmap = new(
        new PixelSize(_size, _size),
        new Vector(96, 96),
        PixelFormat.Rgba8888,
        AlphaFormat.Premul
    );

    private static int[] _iterationResult = new int[_size * _size];

    private static readonly float[] Bayer4X4Lut =
    [
        0.0f / 16.0f, 8.0f / 16.0f, 2.0f / 16.0f, 10.0f / 16.0f,
        12.0f / 16.0f, 4.0f / 16.0f, 14.0f / 16.0f, 6.0f / 16.0f,
        3.0f / 16.0f, 11.0f / 16.0f, 1.0f / 16.0f, 9.0f / 16.0f,
        15.0f / 16.0f, 7.0f / 16.0f, 13.0f / 16.0f, 5.0f / 16.0f
    ];
    
    // https://lospec.com/palette-list/nintendo-gameboy-bgb with reajustments
    private static readonly uint[] FourColorPalette =
    [
        // Order: ABGR
        ((uint)255 << 24) | ((uint)32 << 16) | ((uint)24 << 8) | 8, // Darkest
        ((uint)255 << 24) | ((uint)86 << 16) | ((uint)104 << 8) | 52, // Mid-dark
        ((uint)255 << 24) | ((uint)130 << 16) | ((uint)176 << 8) | 144, // Mid-Light
        ((uint)255 << 24) | ((uint)208 << 16) | ((uint)248 << 8) | 224, // Lightest
    ];

    private const uint EscapeColor = ((uint)255 << 24) | ((uint)11 << 16) | ((uint)9 << 8) | 3;
    
    private const float MandelbrotCenterX = -0.75f;
    private static FractalContext _ctx = new();
    
    public MainWindow()
    {
        InitializeComponent();

        MyImageControl.Source = _bitmap;
        
        PainsimaXSpinner.Value = (decimal)MandelbrotCenterX;

        _ctx = new FractalContext()
        {
            OffsetX = (float)PainsimaXSpinner.Value!,
            OffsetY = (float)PainsimaYSpinner.Value!,
            ZInitRe = (float)SangiphanZSpinner.Value!,
            ZInitIm = (float)SanginiphanZSpinner.Value!,
            CInitRe = (float)SangiphanCSpinner.Value!,
            CInitIm = (float)SanginiphanCSpinner.Value!,
            AlphaRe = 1,
            BetaRe = 1,
            ZReLerpConstToParam = 0
        };
        
        MultiMandelJulia(_ctx);
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float ScalarLerp(float a, float b, float t) => a + (b - a) * t;

    private class FractalContext
    {
        public float OffsetX { get; set; } = 0;
        public float OffsetY { get; set; } = 0;
        public float ZInitRe { get; set; } = 0;
        public float ZInitIm { get; set; } = 0;
        public float CInitRe { get; set; } = 0;
        public float CInitIm { get; set; } = 0;
        public float ZInitExponentRe { get; set; } = 2;
        public float ZInitExponentIm { get; set; } = 0;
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
        public float ZExponentReLerpConstToParam { get; set; } = 0;
        public float ZExponentImLerpConstToParam { get; set; } = 0;
        public float ZoomFactor { get; set; } = 0.0f;
        public int MaxIterations { get; set; } = 100;
        public float EscapeThreshold { get; set; } = 4.0f;
        public float CriteriaCoeff { get; set; } = 1;
        
        // Function ptr (manual delegate) because regular delegates do introduce some lag, noticeable in heavier 
        // criteria functions
        public unsafe delegate*<Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>, Vector128<float>> Criteria { get; set; } = null;
        public float GammaCorrection { get; set; } = 1;
    }
    
    private unsafe void MultiMandelJulia(FractalContext context)
    {
        var ctx = context;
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
        var zExponentReLerpConstToParam = Vector128.Create(ctx.ZExponentReLerpConstToParam);
        var zExponentImLerpConstToParam = Vector128.Create(ctx.ZExponentImLerpConstToParam);
        var criteriaCoeff = Vector128.Create(ctx.CriteriaCoeff);
        var alphaRe = Vector128.Create(ctx.AlphaRe);
        var alphaIm = Vector128.Create(ctx.AlphaIm);
        var betaRe = Vector128.Create(ctx.BetaRe);
        var betaIm = Vector128.Create(ctx.BetaIm);
        var gammaRe = Vector128.Create(ctx.GammaRe);
        var gammaIm = Vector128.Create(ctx.GammaIm);
        var zInitExponentRe = Vector128.Create(ctx.ZInitExponentRe);
        var zInitExponentIm = Vector128.Create(ctx.ZInitExponentIm);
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
                var zExponentRe = Vector128.Lerp(zInitExponentRe, re, zExponentReLerpConstToParam);
                var zExponentIm = Vector128.Lerp(zInitExponentIm, im, zExponentImLerpConstToParam);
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
                    // Alpha and beta are constants, so no need to put in the hot loop
                    var zPolar = CustomMath.Hypot(zRe, zIm);
                    var cPolar = CustomMath.Hypot(cRe, cIm);
                    
                    // Convert to angle: theta = atan2(y, x)
                    // Alpha and beta are constants, so no need to put in the hot loop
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
                
                _iterationResult[rowIdxOffset] = iterationVector.GetElement(0);
                _iterationResult[rowIdxOffset + 1] = iterationVector.GetElement(1);
                _iterationResult[rowIdxOffset + 2] = iterationVector.GetElement(2);
                _iterationResult[rowIdxOffset + 3] = iterationVector.GetElement(3);
            }
        });
        
        PaintCanvas(width, height, ctx);
    }

    private static unsafe void PaintCanvas(int width, int height, FractalContext ctx)
    {
        using var buffer = _bitmap.Lock();
        uint* ptr = (uint*)buffer.Address;
        int stride = buffer.RowBytes / sizeof(uint);
        
        Parallel.For((long)0, height, py =>
        {
            for (int px = 0; px < width; px++)
            {
                int rowIdxOffset = (int)py * width + px;
                int iteration = _iterationResult[rowIdxOffset];
                
                uint color = ToRgbaHex(iteration, ctx.MaxIterations, px, (int)py, ctx.GammaCorrection);
                
                ptr[(int)py * stride + px] = color;
            }
        });
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float CoordToBayer(int x, int y) {
        x &= 3; // & 3 == % 4 (bitwise works for mod powers of 2)
        y &= 3;
        int idx = y * 4 + x; // 2d -> 1d coord. (4 means that there are 4 cols. in 4x4)

        return Bayer4X4Lut[idx];
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint ToRgbaHex(int iteration, int maxIterations, int x, int y, float gammaCorrection)
    {
        const float oneOver255 = 0.003921568627450980f;
        const float veryDarkGray = 1.0f;
        const float veryLightGray = 240.0f;
        const float veryDarkGrayNorm = veryDarkGray * oneOver255;
        const float veryLightGrayNorm = veryLightGray * oneOver255;
        
        float normValue = (float)iteration / maxIterations;
        float gammaCorrect = MathF.Pow(normValue, gammaCorrection);
        
        // Clamp and set as new norm value
        normValue = (gammaCorrect < veryDarkGrayNorm) ? 
            veryDarkGrayNorm : 
            (gammaCorrect > veryLightGrayNorm) ? veryLightGrayNorm : gammaCorrect;
        
        // https://web.archive.org/web/20260626172418/https://spencerszabados.github.io/blog/2022/bayer-dithering/
        // It uses 255 * formula to scale back from normalized (c-1) to represent the discrete grayscale (255 colors)
        // but since we use 4 colors, 3 * formula => 3 and /(4-1) (c=4) cancels out
        float bayerValueFromCoord = CoordToBayer(x, y);
        
        // pixel(x,y) in the original is normalized color, but we get the color from normalized iteration, so it still works
        // also we are using GB palette, it makes things easier
        float ditherValue = bayerValueFromCoord + ((FourColorPalette.Length - 1) * normValue);
        int colorIdx = (int)MathF.Floor(ditherValue);
    
        return (iteration == maxIterations) ? EscapeColor : FourColorPalette[colorIdx];
    }

    private void PagkaduolSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        var exponent = (float)e.NewValue;
        _ctx.ZoomFactor = exponent;
        Pagkaduol.Text = $"Pagkaduol: 10^-{exponent:F}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SangiphanCSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.CInitRe = (float)e.NewValue!;
        SangiphanC.Text = $"SangiphanC: {_ctx.CInitRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SanginiphanCSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.CInitIm = (float)e.NewValue!;
        SanginiphanC.Text = $"SanginiphanC: {_ctx.CInitIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void KinalilukanSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.MaxIterations = (int)e.NewValue;
        Kinalilukan.Text = $"Kinalilukan: {_ctx.MaxIterations}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PainsimaXSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.OffsetX = (float)e.NewValue!;
        PainsimaX.Text = $"Painsima-X: {_ctx.OffsetX}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PainsimaYSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.OffsetY = (float)e.NewValue!;
        PainsimaY.Text = $"Painsima-Y: {_ctx.OffsetY}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasAReSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.AlphaRe = (float)e.NewValue!;
        PakasARe.Text = $"PakasARe: {_ctx.AlphaRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    

    private void PakasBReSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.BetaRe = (float)e.NewValue!;
        PakasBRe.Text = $"PakasBRe: {_ctx.BetaRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void GawasananSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.EscapeThreshold = (float)e.NewValue!;
        Gawasanan.Text = $"Gawasanan: {_ctx.EscapeThreshold}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SelectingItemsControl_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PanukdananComboBox?.SelectedItem is not ComboBoxItem selectedItem) return;
        
        string tag = selectedItem.Tag!.ToString()!;

        unsafe
        {
            _ctx.Criteria = EscapeCriteria.GetFunc(Enum.Parse<EscapeCriteriaName>(tag));
        }
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void PakasPanukdananSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.CriteriaCoeff = (float)e.NewValue!;
        PakasPanukdanan.Text = $"Pakas (Panukdanan): {_ctx.CriteriaCoeff}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void KalamdaganSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.GammaCorrection = (float)e.NewValue!;
        Kalamdagan.Text = $"Kalamdagan: {_ctx.GammaCorrection}";
        
        PaintCanvas(_size, _size, _ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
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

    

    private void SangiphanZSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.ZInitRe = (float)e.NewValue!;
        SangiphanZ.Text = $"SangiphanZ: {_ctx.ZInitRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SanginiphanZSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.ZInitIm = (float)e.NewValue!;
        SanginiphanZ.Text = $"SanginiphanZ: {_ctx.ZInitIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void LerpSliderZRe_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.ZReLerpConstToParam = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void LerpSliderZIm_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.ZImLerpConstToParam = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void LerpSliderCRe_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.CReLerpConstToParam = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void LerpSliderCIm_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.CImLerpConstToParam = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void MyImageControl_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var control = sender as Control;

        var (viewportX, viewportY) = e.GetPosition(control);
        viewportX /= control!.Bounds.Width;
        viewportY /= control!.Bounds.Height;

        var width = _bitmap.Size.Width;
        var height = _bitmap.Size.Height;

        float actualX = (float)(viewportX * width);
        float actualY = (float)(viewportY * height);

        float exponent = (float)PagkaduolSlider.Value;
        float centerX =  0.0f + (float)PainsimaXSpinner.Value!; 
        float centerY =  0.0f - (float)PainsimaYSpinner.Value!;

        float halfWidth  = (2.5f / MathF.Pow(10, exponent)) * 0.5f;
        float halfHeight = (2.5f / MathF.Pow(10, exponent)) * 0.5f;

        float xmin = centerX - halfWidth;
        float xmax = centerX + halfWidth;
        float ymin = centerY - halfHeight;
        float ymax = centerY + halfHeight;
        
        float invHeight = (float)(1f / height);
        float invWidth = (float)(1f / width);
        
        float im = ymin + (actualY * invHeight) * (ymax - ymin);
        float re = xmin + (actualX * invWidth) * (xmax - xmin);
        
        // at 0 = Set C
        // at 1 = Freeze C
        _ctx.CInitRe = ScalarLerp(re, _ctx.CInitRe, _ctx.ZReLerpConstToParam);
        _ctx.CInitIm = ScalarLerp(im, _ctx.CInitIm, _ctx.ZReLerpConstToParam);

        // at 0 = Freeze Z_init 
        // at 1 = Set Z_init
        _ctx.ZInitRe = ScalarLerp(_ctx.ZInitRe, re, _ctx.ZReLerpConstToParam);
        _ctx.ZInitIm = ScalarLerp(_ctx.ZInitIm, im, _ctx.ZReLerpConstToParam);
        
        SangiphanCSpinner.Value = (decimal)_ctx.CInitRe;
        SanginiphanCSpinner.Value = (decimal)_ctx.CInitIm;
        SangiphanZSpinner.Value = (decimal)_ctx.ZInitRe;
        SanginiphanZSpinner.Value = (decimal)_ctx.ZInitIm;
    }

    private void ResolusyongNaturalSelection_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ResolusyongNaturalSelection?.SelectedItem is not int item) return;
        
        ResolusyongNatural.Text = $"Resolusyong Natural: {item}";
        
        _size = item;
        
        _bitmap = new WriteableBitmap(
            new PixelSize(_size, _size),
            new Vector(96, 96),
            PixelFormat.Rgba8888,
            AlphaFormat.Premul
        );

        _iterationResult = new int[_size * _size];
        
        MyImageControl.Source = _bitmap;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasAImSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.AlphaIm = (float)e.NewValue!;
        PakasAIm.Text = $"PakasAIm: {_ctx.AlphaIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasBImSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.BetaIm = (float)e.NewValue!;
        PakasBIm.Text = $"PakasBIm: {_ctx.BetaIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasGReSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.GammaRe = (float)e.NewValue!;
        PakasGRe.Text = $"PakasGRe: {_ctx.GammaRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasGImSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.GammaIm = (float)e.NewValue!;
        PakasGIm.Text = $"PakasGIm: {_ctx.GammaIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }


    private void ZLabAReSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.ZInitExponentRe = (float)e.NewValue!;
        ZLabARe.Text = $"Z Lab-a Re: {_ctx.ZInitExponentRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void ZLabAImSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.ZInitExponentIm = (float)e.NewValue!;
        ZLabAIm.Text = $"Z Lab-a Im: {_ctx.ZInitExponentIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void CLabAReSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.CExponentRe = (float)e.NewValue!;
        CLabARe.Text = $"C Lab-a Re: {_ctx.CExponentRe}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void CLabAImSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.CExponentIm = (float)e.NewValue!;
        CLabAIm.Text = $"C Lab-a Im: {_ctx.CExponentIm}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void LerpSliderZExponentRe_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.ZExponentReLerpConstToParam = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void LerpSliderZExponentIm_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.ZExponentImLerpConstToParam = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
}