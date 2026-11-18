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

    private static readonly float[] Bayer4X4Lut =
    [
        0.0f / 16.0f, 8.0f / 16.0f, 2.0f / 16.0f, 10.0f / 16.0f,
        12.0f / 16.0f, 4.0f / 16.0f, 14.0f / 16.0f, 6.0f / 16.0f,
        3.0f / 16.0f, 11.0f / 16.0f, 1.0f / 16.0f, 9.0f / 16.0f,
        15.0f / 16.0f, 7.0f / 16.0f, 13.0f / 16.0f, 5.0f / 16.0f
    ];
    
    private static readonly uint[] FourColorPalette =
    [
        // Order: ARGB
        ((uint)255 << 24) | ((uint)32 << 16) | ((uint)24 << 8) | 8, // Darkest
        ((uint)255 << 24) | ((uint)86 << 16) | ((uint)104 << 8) | 52, // Mid-dark
        ((uint)255 << 24) | ((uint)112 << 16) | ((uint)192 << 8) | 136, // Mid-Light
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
            Alpha = 1,
            Beta = 1,
            ZReLerpConstToParam = 0
        };
        
        MultiMandelJulia(_ctx);
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private class FractalContext
    {
        public float OffsetX { get; set; } = 0;
        public float OffsetY { get; set; } = 0;
        public float ZInitRe { get; set; } = 0;
        public float ZInitIm { get; set; } = 0;
        public float CInitRe { get; set; } = 0;
        public float CInitIm { get; set; } = 0;
        public float Alpha { get; set; } = 1;
        public float Beta { get; set; } = 1;
        public float ZReLerpConstToParam { get; set; } = 0;
        public float ZImLerpConstToParam { get; set; } = 0;
        public float CReLerpParamToConst { get; set; } = 0;
        public float CImLerpParamToConst { get; set; } = 0;
        public float Zoom { get; set; } = 1.0f;
        public int MaxIterations { get; set; } = 100;
        public float EscapeThreshold { get; set; } = 4.0f;
        public float CriteriaCoeff { get; set; } = 1;
        public Func<float, float, float, float, float>? Criteria { get; set; } = null;
        public float GammaCorrection { get; set; } = 1;
        


        // Exponents later will be made
    }
    
    private unsafe void MultiMandelJulia(FractalContext context)
    {
        var ctx = context;
        var criteria = ctx.Criteria ?? EscapeCriteria.EuclideanDist;
        
        float centerX =  0.0f + ctx.OffsetX; 
        float centerY =  0.0f - ctx.OffsetY;

        float halfWidth  = (2.5f / ctx.Zoom) * 0.5f;
        float halfHeight = (2.5f / ctx.Zoom) * 0.5f;

        float xMin = centerX - halfWidth;
        float xMax = centerX + halfWidth;
        float yMin = centerY - halfHeight;
        float yMax = centerY + halfHeight;

        int height = (int)_bitmap.Size.Height;
        int width  = (int)_bitmap.Size.Width;
        float invHeight = 1f / height;
        float invWidth = 1f / width;

        using var buffer = _bitmap.Lock();
        uint* ptr = (uint*)buffer.Address;
        int stride = buffer.RowBytes / sizeof(uint);
        
        Parallel.For((long)0, height, py =>
        {
            float im = yMin + (py * invHeight) * (yMax - yMin);

            for (int px = 0; px < width; px++)
            {
                float re = xMin + (px * invWidth) * (xMax - xMin);
                
                // NOTES:
                // One lerp slider for all = Simple Mandelbrot (0) to Julia (1)
                //
                // Re (zRe, cRe) and Im (zIm, cIm) slider = Shearing if not (0, 0) [Mandelbrot] or (1, 1) [Julia]
                //
                // All four separate sliders = Hyperplane shearing if not (0, 0, 0, 0) [Mandelbrot] or
                // (1, 1, 1, 1) [Julia]
                
                float zRe = Lerp(ctx.ZInitRe, re, ctx.ZReLerpConstToParam);
                float zIm = Lerp(ctx.ZInitIm, im, ctx.ZImLerpConstToParam);
                float cRe = Lerp(re, ctx.CInitRe, ctx.CReLerpParamToConst);
                float cIm = Lerp(im, ctx.CInitIm, ctx.CImLerpParamToConst);
                
                int iteration = 0;
                
                while ((ctx.CriteriaCoeff * criteria(zRe, zIm, cRe, cIm) <= ctx.EscapeThreshold) 
                       && iteration < ctx.MaxIterations)
                {
                    float zReNext = (ctx.Alpha * zRe * zRe) - (ctx.Alpha * zIm * zIm) + (ctx.Beta * cRe);
                    zIm = 2.0f * ctx.Alpha * zRe * zIm + (ctx.Beta * cIm);
                    zRe = zReNext;
                    iteration++;
                }
                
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
        _ctx.Zoom = MathF.Pow(10, exponent);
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

    private void PakasASpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.Alpha = (float)e.NewValue!;
        PakasA.Text = $"PakasA: {_ctx.Alpha}";
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    

    private void PakasBSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        _ctx.Beta = (float)e.NewValue!;
        PakasB.Text = $"PakasB: {_ctx.Beta}";
        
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

        _ctx.Criteria = EscapeCriteriaLookup[tag];
        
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
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    

    private static class EscapeCriteria
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float EuclideanDist(float zRe, float zIm, float cRe, float cIm) => zRe * zRe + zIm * zIm;
        
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // // EuclideanDist = DeaneucliDist (DEE-an-NU-kli)
        // public static float DeaneucliDist(float zRe, float zIm, float cRe, float cIm) => zRe * zRe - zIm * zIm;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ManhattanDist(float zRe, float zIm, float cRe, float cIm) => 
            MathF.Abs(zRe) - MathF.Abs(zIm);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ChebyshevDist(float zRe, float zIm, float cRe, float cIm) => 
            MathF.Max(MathF.Abs(zRe), MathF.Abs(zIm));
        
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float QuadraticDist(float zRe, float zIm, float cRe, float cIm) => 
        //     (zRe * zRe) + (zRe * zIm) + (zIm * zIm);
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float PoincareMetric(float zRe, float zIm, float cRe, float cIm)
        // {
        //     // From inverse hyperbolic tan version of the metric and using the ln version of arctanh
        //     float numerator = MathF.Sqrt(
        //         ((zRe - cRe) * (zRe - cRe)) 
        //         + ((zIm - cIm) * (zRe - cIm)) 
        //     );
        //
        //     float denominator = MathF.Sqrt(
        //         ((1 - (zRe * cRe) + (zIm * cIm)) * (1 - (zRe * cRe) + (zIm * cIm)) ) 
        //         + (((zIm * cRe) - (zRe * cIm)) * ((zIm * cRe) - (zRe * cIm)))
        //     );
        //
        //     float x = numerator / denominator;
        //     
        //     return MathF.Log(MathF.Abs((1 + x) / (1 - x)));
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float Atan2(float zRe, float zIm, float cRe, float cIm) => MathF.Atan2(zIm, zRe);
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float Factorial(float zRe, float zIm, float cRe, float cIm)
        // {
        //     float x = (zRe * zRe - zIm * zIm); // Using the real part of z^2 looks cooler
        //     
        //     // Stirling approximation sqrt(2pi * x) * (x / e) ** x
        //     return (x < 0)
        //         // Flip the sign of x to avoid NaN in Sqrt and others
        //         ? (1 / (MathF.Sqrt(2 * MathF.PI * MathF.Abs(x)) * MathF.Pow(MathF.Abs(MathF.Abs(x) / MathF.E), MathF.Abs(x))))
        //           * (MathF.PI / MathF.Sin(MathF.PI * x))
        //         : MathF.Sqrt(2 * MathF.PI * x) * MathF.Pow(x / MathF.E, x);
        // }
        //     
        //
        // // Need Math.Abs() in base because Math.Pow is actually using the exp version i.e. e^(y ln x)
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float XPowY(float zRe, float zIm, float cRe, float cIm) => MathF.Pow(Math.Abs(zRe), zIm);
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float BCE(float zRe, float zIm, float cRe, float cIm) =>
        //     ((cRe * MathF.Log(MathF.Abs(zRe)) + (1 - cRe) * MathF.Log(MathF.Abs(1 - zRe)))
        //      + (cIm * MathF.Log(MathF.Abs(zIm)) + (1 - cIm) * MathF.Log(MathF.Abs(1 - zIm)))) * -0.5f;
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float KLDivergence(float zRe, float zIm, float cRe, float cIm) =>
        //     (cRe * (MathF.Log(MathF.Abs(cRe)) - MathF.Log(MathF.Abs(zRe))))
        //     + (cIm * (MathF.Log(MathF.Abs(cIm)) - MathF.Log(MathF.Abs(zIm))));
        //
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float HingeLoss(float zRe, float zIm, float cRe, float cIm) =>
        //     (MathF.Max(0, 1 - (cRe * zRe)) + MathF.Max(0, 1 - (cIm * zIm))) * 0.5f;
        //
        // // Hamming = Mingham
        // // Produces way cooler graphs when you invert the original Hamming Distortion formula
        // // Need to crank up the escape criteria coefficient tho and slide the transendation slider a bit to see it
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float MinghamDistortion(float zRe, float zIm, float cRe, float cIm) => 
        //     Convert.ToInt32(Math.Abs(zRe - cRe) < 0.001f) + Convert.ToInt32(Math.Abs(zIm - cIm) < 0.001f) + 1e-7f;
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float CanberraDist(float zRe, float zIm, float cRe, float cIm) =>
        //     (Math.Abs(zRe - cRe) / (Math.Abs(zRe) + MathF.Abs(cRe) + 0.000001f))
        //     + (Math.Abs(zIm - cIm) / (Math.Abs(zIm) + MathF.Abs(cIm) + 0.000001f));
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float MSE(float zRe, float zIm, float cRe, float cIm) =>
        //     ((cRe - zRe) * (cRe - zRe)) + ((cIm - zIm) * (cIm - zIm)) * 0.5f;
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float BinetFibonacci(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const float phi = 1.618033988749895f; // Golden ratio
        //     const float psiBase = 0.6180339887498948f; // Conjugate of golden ratio (negative is applied later)
        //     const float invSqrt5 = 0.4472135954999579f;
        //     float n = zRe * zRe - zIm * zIm; // Looks a lot cooler lol
        //     
        //     return (MathF.Pow(phi, n) - (-MathF.Pow(psiBase, n))) * invSqrt5;
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float IoU(float zRe, float zIm, float cRe, float cIm)
        // {
        //     float yAndYHat = (cRe * zRe) + (cIm * zIm);
        //     float y = cRe + cIm;
        //     float yHat = zRe + zIm;
        //     
        //     return 1 - (yAndYHat / (y + yHat - yAndYHat + 1e-7f));
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float PoissonLoss(float zRe, float zIm, float cRe, float cIm) => 
        //     (zRe - (cRe * MathF.Log(Math.Abs(zRe) + 1e-7f))) 
        //     + (zIm - (cIm * MathF.Log(Math.Abs(zIm)+ 1e-7f)));
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float DiceLoss(float zRe, float zIm, float cRe, float cIm) =>
        //     1 - (((cRe * zRe) + (cIm * zIm) * 2) / (cRe + cIm + zRe + zIm + 1e-7f));
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float Softmax(float zRe, float zIm, float cRe, float cIm)
        // {
        //     float sum = MathF.Exp(zRe) + MathF.Exp(zIm) + MathF.Exp(cRe) + MathF.Exp(cIm) + 1e-7f;
        //
        //     return (MathF.Exp(zRe) / sum) + (MathF.Exp(zIm) / sum) + (MathF.Exp(cRe) / sum) +  (MathF.Exp(cIm) / sum);
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float HuberLoss(float zRe, float zIm, float cRe, float cIm)
        // {
        //     float lowercaseDelta = MathF.Abs(cRe - cIm);
        //
        //     return (HuberLossHelper(cRe, zRe, lowercaseDelta) 
        //             + HuberLossHelper(cIm, zIm, lowercaseDelta)) * 0.5f;
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // private static float HuberLossHelper(float y, float yHat, float lowercaseDelta)
        // {
        //     float difference = y - yHat;
        //
        //     return (MathF.Abs((difference)) <= lowercaseDelta)
        //         ? 0.5f * difference * difference
        //         : lowercaseDelta * MathF.Abs(difference) - (0.5f * lowercaseDelta * lowercaseDelta);
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float ContrastiveLoss(float zRe, float zIm, float cRe, float cIm)
        // {
        //     float distanceSquared = ((zRe - cRe) * (zRe - cRe)) + ((zIm - cIm) * (zIm - cIm));
        //     float margin = MathF.Sqrt(cRe * cRe + zIm * cIm + 1e-7f); // Looks cool
        //     
        //     // Similar = closer (treat this coords. as embeddings)
        //     float label = Convert.ToInt32(Math.Abs(MathF.Atan2(zIm, zRe) - MathF.Atan2(cIm, cRe)) < 0.01f);
        //
        //     return 0.5f * ((label * distanceSquared) + ((1 - label) * 
        //         MathF.Pow(MathF.Max(0, margin - MathF.Sqrt(distanceSquared + 1e-7f)), 2)));
        // }
        //
        // // I guess forgetting to add Sqrt in denominator makes it more interesting than vanilla Cosine Similarity lol
        // // Cosine -> Sineco (Sai-neko or Sine-ko)
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float SinecoDissimilarity(float zRe, float zIm, float cRe, float cIm) =>
        //     ((zRe * cRe) + (zIm * cIm)) / ((zRe * zRe + zIm * zIm) * (cRe * cRe + cIm * cIm) + 1e-7f);
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float Logistic(float zRe, float zIm, float cRe, float cIm)
        // {
        //     float l = (zRe * zRe + zIm * zIm);
        //     float k = (cRe * cRe + cIm * cIm);
        //     float x = zRe * zIm - cRe * cIm;
        //     float xMidpoint = x * 0.5f;
        //
        //     return l / (1 + MathF.Exp(-k * (x - xMidpoint)));
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float BinetFibonacciComplete(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const float phi = 1.618033988749895f; // Golden ratio
        //     const float invSqrt5 = 0.4472135954999579f;
        //     float n = zRe * zRe - zIm * zIm; // Looks a lot cooler lol
        //     
        //     return (MathF.Pow(phi, n) - (MathF.Cos(MathF.PI * n) * MathF.Pow(phi, -n))) * invSqrt5;
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float PadovanFormula(float zRe, float zIm, float cRe, float cIm)
        // {
        //     // Basically same as Perrin but with custom coeff.
        //     const float plasticRatio = 1.32471795724474602596f;
        //     const float r = 0.8688369618327093018065699f;
        //     const float lnR = -0.14059978716148092f;
        //     const float atan2PositiveConjugate = 2.4377349322883166f;
        //     const float atan2NegativeConjugate = -atan2PositiveConjugate;
        //     const float ePowAtan2PositiveConjugate = 0.08735850045201976f;
        //     const float ePowAtan2NegativeConjugate = 11.447082937844542f;
        //
        //     // ABC
        //     float a = cRe * cRe + cIm * cIm;
        //     float b = cRe * cRe - cIm * cIm;
        //     float c = cRe * cIm + cIm * cRe;
        //     
        //     // Plastic ratio
        //     // No Im
        //     float firstTerm = MathF.Pow(plasticRatio, zRe + cRe);
        //
        //     // -0.66 + 0.56i
        //     float rPow = MathF.Pow(r, zRe );
        //     float secondTermExps = rPow * MathF.Pow(ePowAtan2PositiveConjugate, zIm);
        //     float secondTermTrigo = (zIm * lnR) + (zRe * atan2PositiveConjugate);
        //     
        //     float secondTermRe = secondTermExps * MathF.Cos(secondTermTrigo);
        //     float secondTermIm = secondTermExps * MathF.Sin(secondTermTrigo);
        //     
        //     // -0.66 - 0.56i
        //     float thirdTermExps = rPow * MathF.Pow(ePowAtan2NegativeConjugate, zIm);
        //     float thirdTermTrigo = (zIm * lnR) + (zRe * atan2NegativeConjugate);
        //     
        //     float thirdTermRe = thirdTermExps * MathF.Cos(thirdTermTrigo);
        //     float thirdTermIm = thirdTermExps * MathF.Sin(thirdTermTrigo);
        //     
        //     // Sum total
        //     float re = (a * firstTerm) + (b * secondTermRe) + (c * thirdTermRe);
        //     float im = (b * secondTermIm) + (c * thirdTermIm);
        //
        //     return re * re + im * im; // Assume squared magnitude
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float PerrinFormula(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const float plasticRatio = 1.32471795724474602596f;
        //     const float r = 0.8688369618327093018065699f;
        //     const float lnR = -0.14059978716148092f;
        //     const float atan2PositiveConjugate = 2.4377349322883166f;
        //     const float atan2NegativeConjugate = -atan2PositiveConjugate;
        //     const float ePowAtan2PositiveConjugate = 0.08735850045201976f;
        //     const float ePowAtan2NegativeConjugate = 11.447082937844542f;
        //     
        //     // Plastic ratio
        //     // No Im
        //     float firstTerm = MathF.Pow(plasticRatio, zRe + cRe);
        //
        //     // -0.66 + 0.56i
        //     float rPow = MathF.Pow(r, zRe );
        //     float secondTermExps = rPow * MathF.Pow(ePowAtan2PositiveConjugate, zIm);
        //     float secondTermTrigo = (zIm * lnR) + (zRe * atan2PositiveConjugate);
        //     
        //     float secondTermRe = secondTermExps * MathF.Cos(secondTermTrigo);
        //     float secondTermIm = secondTermExps * MathF.Sin(secondTermTrigo);
        //     
        //     // -0.66 - 0.56i
        //     float thirdTermExps = rPow * MathF.Pow(ePowAtan2NegativeConjugate, zIm);
        //     float thirdTermTrigo = (zIm * lnR) + (zRe * atan2NegativeConjugate);
        //     
        //     float thirdTermRe = thirdTermExps * MathF.Cos(thirdTermTrigo);
        //     float thirdTermIm = thirdTermExps * MathF.Sin(thirdTermTrigo);
        //     
        //     // Sum total
        //     float re = firstTerm + secondTermRe + thirdTermRe;
        //     float im = secondTermIm + thirdTermIm;
        //
        //     return re * re + im * im; // Assume squared magnitude
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float PellFormula(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const float silverRatio = 2.414213562373095f; // 1 + sqrt(2)
        //     const float silverRatioAbsComplement = 0.4142135623730950f; // |1 - sqrt(2)|
        //     const float inv2Sqrt2 = 0.3535533905932738f; // 1 / (2 * sqrt(2))
        //     float n = zRe * zRe - zIm * zIm; // Looks a lot cooler lol
        //     
        //     // Need cos because it glitches when plotted since it produces complex numbers
        //     // Only use the real part, similar to Binet full form
        //     return (MathF.Pow(silverRatio, n) - (MathF.Cos(MathF.PI * n) 
        //         * MathF.Pow(silverRatioAbsComplement, n))) * inv2Sqrt2;
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float RastriginFunction(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const int a = 10;
        //     const int n = 4; // only 4 vars.
        //     const float twoPi = MathF.PI * 2;
        //     
        //     return (a * n) + ((zRe * zRe) - (a * MathF.Cos(twoPi * zRe)))
        //         + ((zIm * zIm) - (a * MathF.Cos(twoPi * zIm)))
        //         + ((cRe * cRe) - (a * MathF.Cos(twoPi * cRe)))
        //         + ((cIm * cIm) - (a * MathF.Cos(twoPi * cIm)));
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float GriewankFunction(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const float oneFourThousandth = 0.00025f; // 1/4000
        //     const float invSqrt1 = 1;
        //     const float invSqrt2 = 0.7071067811865475f;
        //     const float invSqrt3 = 0.5773502691896258f;
        //     const float invSqrt4 = 0.5f; 
        //     
        //     float sumPart = zRe * zRe + zIm * zIm + cRe * cRe + cIm * cIm;
        //     float productPart = MathF.Cos(zRe * invSqrt1) * MathF.Cos(zIm * invSqrt2) 
        //         * MathF.Cos(cRe * invSqrt3) * MathF.Cos(cIm * invSqrt4);
        //     
        //     
        //     return 1 + (oneFourThousandth * sumPart) - productPart;
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float RoughGriewankFunction(float zRe, float zIm, float cRe, float cIm)
        // {
        //     const float oneFourThousandth = 0.00025f; // 1/4000
        //     const float inv2Sqrt1 = 0.5f;
        //     const float inv2Sqrt2 = 0.3535533905932738f;
        //     const float inv2Sqrt3 = 0.2886751345948129f;
        //     const float inv2Sqrt4 = 0.25f; 
        //     
        //     float sumPart = zRe * zRe + zIm * zIm + cRe * cRe + cIm * cIm;
        //     float productPart = (MathF.Abs(MathF.Cos(zRe * inv2Sqrt1)) - MathF.Abs(MathF.Sin(zRe * inv2Sqrt1)))
        //         + (MathF.Abs(MathF.Cos(zIm * inv2Sqrt2)) - MathF.Abs(MathF.Sin(zIm * inv2Sqrt2)))
        //         + (MathF.Abs(MathF.Cos(cRe * inv2Sqrt3)) - MathF.Abs(MathF.Sin(cRe * inv2Sqrt3)))
        //         + (MathF.Abs(MathF.Cos(cIm * inv2Sqrt4)) - MathF.Abs(MathF.Sin(cIm * inv2Sqrt4)));
        //     
        //     
        //     return 1 + (oneFourThousandth * sumPart) - productPart;
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float EggholderFunction(float zRe, float zIm, float cRe, float cIm)
        // {
        //     // More interesting than x^2 + y^2
        //     float x = zRe * zRe - zIm * zIm;
        //     float y = cRe * cRe - cIm * cIm;
        //     float firstSine = MathF.Sin(MathF.Sqrt(MathF.Abs((x * 0.5f) + y + 47)));
        //     float secondSine = MathF.Sin(MathF.Sqrt(MathF.Abs(x - (y + 47))));
        //     
        //     return -((y + 47) * firstSine) - (x * secondSine);
        // }
        //
        // [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // public static float EuclideanDistZtoC(float zRe, float zIm, float cRe, float cIm) =>
        //     (zRe * cRe * zRe * cRe) + (zIm * cIm * zIm * cIm);
    }

    private static readonly Dictionary<string, Func<float, float, float, float, float>> EscapeCriteriaLookup = new()
    {
        { "Euclidean", EscapeCriteria.EuclideanDist },
        // { "Deaneucli", EscapeCriteria.DeaneucliDist },
        { "Manhattan", EscapeCriteria.ManhattanDist },
        { "Chebyshev", EscapeCriteria.ChebyshevDist },
        // { "Quadratic", EscapeCriteria.QuadraticDist },
        // { "Poincare", EscapeCriteria.PoincareMetric },
        // { "Atan2", EscapeCriteria.Atan2 },
        // { "Factorial", EscapeCriteria.Factorial },
        // { "XPowY", EscapeCriteria.XPowY },
        // { "BCE", EscapeCriteria.BCE },
        // { "KL", EscapeCriteria.KLDivergence },
        // { "Hinge", EscapeCriteria.HingeLoss },
        // { "Mingham", EscapeCriteria.MinghamDistortion },
        // { "Canberra", EscapeCriteria.CanberraDist },
        // { "MSE", EscapeCriteria.MSE },
        // { "Binet", EscapeCriteria.BinetFibonacci },
        // { "IoU", EscapeCriteria.IoU },
        // { "Poisson", EscapeCriteria.PoissonLoss },
        // { "Dice", EscapeCriteria.DiceLoss },
        // { "Softmax", EscapeCriteria.Softmax },
        // { "Huber", EscapeCriteria.HuberLoss },
        // { "Contrastive", EscapeCriteria.ContrastiveLoss },
        // { "SinecoDissimilarity", EscapeCriteria.SinecoDissimilarity },
        // { "Logistic", EscapeCriteria.Logistic },
        // { "BinetComplete", EscapeCriteria.BinetFibonacciComplete },
        // { "Padovan", EscapeCriteria.PadovanFormula },
        // { "Perrin", EscapeCriteria.PerrinFormula },
        // { "Pell", EscapeCriteria.PellFormula },
        // { "Rastrigin", EscapeCriteria.RastriginFunction },
        // { "Griewank", EscapeCriteria.GriewankFunction },
        // { "RoughGriewank", EscapeCriteria.RoughGriewankFunction },
        // { "Eggholder", EscapeCriteria.EggholderFunction },
        // { "EuclideanZtoC", EscapeCriteria.EuclideanDistZtoC },
    };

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
        _ctx.CReLerpParamToConst = (float)e.NewValue;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void LerpSliderCIm_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _ctx.CImLerpParamToConst = (float)e.NewValue;
        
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
        
        float invHeight = (float)(1 / height);
        float invWidth = (float)(1 / width);
        
        float im = ymin + (actualY * invHeight) * (ymax - ymin);
        float re = xmin + (actualX * invWidth) * (xmax - xmin);
        
        // at 0 = Set C
        // at 1 = Freeze C
        _ctx.CInitRe = Lerp(re, _ctx.CInitRe, _ctx.ZReLerpConstToParam);
        _ctx.CInitIm = Lerp(im, _ctx.CInitIm, _ctx.ZReLerpConstToParam);

        // at 0 = Freeze Z_init 
        // at 1 = Set Z_init
        _ctx.ZInitRe = Lerp(_ctx.ZInitRe, re, _ctx.ZReLerpConstToParam);
        _ctx.ZInitIm = Lerp(_ctx.ZInitIm, im, _ctx.ZReLerpConstToParam);
        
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
        
        MyImageControl.Source = _bitmap;
        
        MultiMandelJulia(_ctx);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
}