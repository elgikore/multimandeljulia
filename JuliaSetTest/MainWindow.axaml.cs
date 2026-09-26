using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

    private static bool _isMandelbrot = true;
    private const int Mandelbrot = 0;
    private const int Julia = 1;
    private static float _lastLerpValue = Mandelbrot;
    
    public MainWindow()
    {
        InitializeComponent();

        MyImageControl.Source = _bitmap;

        PangontrolZ.IsVisible = _isMandelbrot;
        PangontrolC.IsVisible = !_isMandelbrot;
        PainsimaXSpinner.Value = (_isMandelbrot) ? -0.75m : 0m;
        PangontrolLerp.IsVisible = !_isMandelbrot;
        
        MultiMandelJulia((float)PainsimaXSpinner.Value!, 
            (float)PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            1,
            1,
            _lastLerpValue);
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    
    private unsafe void MultiMandelJulia(
        float offsetX, 
        float offsetY, 
        float zInitRe,
        float zInitIm,
        float cInitRe, 
        float cInitIm,
        float alpha,
        float beta,
        float mandelJuliaLerp,
        float zoom = 1.0f, 
        int maxIterations = 100,
        float escapeThreshold = 4.0f,
        float criteriaCoeff = 1,
        Func<float, float, float, float, float>? criteria = null,
        float gammaCorrection = 1)
    {
        criteria ??= EscapeCriteria.EuclideanDist;
        
        float centerX =  0.0f + offsetX; 
        float centerY =  0.0f - offsetY;

        float halfWidth  = (2.5f / zoom) * 0.5f;
        float halfHeight = (2.5f / zoom) * 0.5f;

        float xmin = centerX - halfWidth;
        float xmax = centerX + halfWidth;
        float ymin = centerY - halfHeight;
        float ymax = centerY + halfHeight;

        int height = (int)_bitmap.Size.Height;
        int width  = (int)_bitmap.Size.Width;

        using var buffer = _bitmap.Lock();
        uint* ptr = (uint*)buffer.Address;
        int stride = buffer.RowBytes / sizeof(uint);
        
        Parallel.For((long)0, height, py =>
        {
            float im = ymin + ((float)py / height) * (ymax - ymin);

            for (int px = 0; px < width; px++)
            {
                float re = xmin + ((float)px / width) * (xmax - xmin);
                
                float zRe = Lerp(zInitRe, re, mandelJuliaLerp);
                float zIm = Lerp(zInitIm, im, mandelJuliaLerp);
                float cRe = Lerp(re, cInitRe, mandelJuliaLerp);
                float cIm = Lerp(im, cInitIm, mandelJuliaLerp);
                
                int iteration = 0;
                
                while ((criteriaCoeff * criteria(zRe, zIm, cRe, cIm) <= escapeThreshold) && iteration < maxIterations)
                {
                    float zReNext = (alpha * zRe * zRe) - (alpha * zIm * zIm) + (beta * cRe);
                    zIm = 2.0f * alpha * zRe * zIm + (beta * cIm);
                    zRe = zReNext;
                    iteration++;
                }
                
                uint color = ToRgbaHex(iteration, maxIterations, px, (int)py, gammaCorrection);
                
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
        float newVal = (float)e.NewValue;
        Pagkaduol.Text = $"Pagkaduol: 10^-{newVal:F}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!, 
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!,
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, newVal), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!
        );
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SangiphanCSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        SangiphanC.Text = $"SangiphanC: {newVal}";
        _lastLerpValue = Julia;
        
        MultiMandelJulia(
            (float)PainsimaXSpinner.Value!, 
            (float)PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            newVal, 
            (float)SanginiphanCSpinner.Value!,
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SanginiphanCSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        SanginiphanC.Text = $"SanginiphanC: {newVal}";
        _lastLerpValue = Julia;
        
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            newVal, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void KinalilukanSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        int newVal = (int)e.NewValue;
        Kinalilukan.Text = $"Kinalilukan: {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            newVal,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PainsimaXSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PainsimaX.Text = $"Painsima-X: {newVal}";
        MultiMandelJulia(
            newVal, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PainsimaYSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PainsimaY.Text = $"Painsima-Y: {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            newVal,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void ResolusyongLoobSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        int newVal = (int)e.NewValue!;
        ResolusyongNatural.Text = $"Resolusyong Natural: {newVal}";
        _size = newVal;
        
        _bitmap = new WriteableBitmap(
            new PixelSize(_size, _size),
            new Vector(96, 96),
            PixelFormat.Rgba8888,
            AlphaFormat.Premul
        );
        
        MyImageControl.Source = _bitmap;

        MultiMandelJulia((float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!,
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value),
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasASpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PakasA.Text = $"PakasA: {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            newVal,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    

    private void PakasBSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PakasB.Text = $"PakasB: {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            newVal,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void GawasananSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        Gawasanan.Text = $"Gawasanan: {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            newVal,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SelectingItemsControl_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PanukdananComboBox?.SelectedItem is not ComboBoxItem selectedItem) return;
        
        string tag = selectedItem.Tag!.ToString()!;
        
        MultiMandelJulia(
            (float)PainsimaXSpinner.Value!, 
            (float)PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[tag],
            (float)KalamdaganSlider.Value!);
        
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void PakasPanukdananSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PakasPanukdanan.Text = $"Pakas (Panukdanan): {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            newVal,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void KalamdaganSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        Kalamdagan.Text = $"Kalamdagan: {newVal}";
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            newVal);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void PaagiComboBox_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PaagiComboBox?.SelectedItem is not ComboBoxItem selectedItem) return;
        
        string tag = selectedItem.Tag!.ToString()!;
        PangontrolLerp.IsVisible = false;

        switch (tag)
        {
            case "Mandelbrot":
                _isMandelbrot = true;
                PangontrolZ.IsVisible = _isMandelbrot;
                PangontrolC.IsVisible = !_isMandelbrot;
                _lastLerpValue = Mandelbrot;
                
                MultiMandelJulia(
                    (float)PainsimaXSpinner.Value!, 
                    (float)PainsimaYSpinner.Value!,
                    (float)SangiphanZSpinner.Value!,
                    (float)SanginiphanZSpinner.Value!,
                    (float)SangiphanCSpinner.Value!, 
                    (float)SanginiphanCSpinner.Value!, 
                    (float)PakasASpinner.Value!,
                    (float)PakasBSpinner.Value!,
                    _lastLerpValue,
                    MathF.Pow(10, (float)PagkaduolSlider.Value), 
                    (int)KinalilukanSlider.Value,
                    (float)GawasananSpinner.Value!,
                    (float)PakasPanukdananSpinner.Value!,
                    EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
                    (float)KalamdaganSlider.Value!);
                break;
            case "Julia":
                _isMandelbrot = false;
                PangontrolZ.IsVisible = _isMandelbrot;
                PangontrolC.IsVisible = !_isMandelbrot;
                _lastLerpValue = Julia;
                
                MultiMandelJulia(
                    (float)PainsimaXSpinner.Value!, 
                    (float)PainsimaYSpinner.Value!,
                    (float)SangiphanZSpinner.Value!,
                    (float)SanginiphanZSpinner.Value!,
                    (float)SangiphanCSpinner.Value!, 
                    (float)SanginiphanCSpinner.Value!, 
                    (float)PakasASpinner.Value!,
                    (float)PakasBSpinner.Value!,
                    _lastLerpValue,
                    MathF.Pow(10, (float)PagkaduolSlider.Value), 
                    (int)KinalilukanSlider.Value,
                    (float)GawasananSpinner.Value!,
                    (float)PakasPanukdananSpinner.Value!,
                    EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
                    (float)KalamdaganSlider.Value!);
                break;
            default:
                _isMandelbrot = false;
                PangontrolZ.IsVisible = false;
                PangontrolC.IsVisible = false;
                PangontrolLerp.IsVisible = true;
                
                MultiMandelJulia(
                    (float)PainsimaXSpinner.Value!, 
                    (float)PainsimaYSpinner.Value!,
                    (float)SangiphanZSpinner.Value!,
                    (float)SanginiphanZSpinner.Value!,
                    (float)SangiphanCSpinner.Value!, 
                    (float)SanginiphanCSpinner.Value!, 
                    (float)PakasASpinner.Value!,
                    (float)PakasBSpinner.Value!,
                    _lastLerpValue,
                    MathF.Pow(10, (float)PagkaduolSlider.Value), 
                    (int)KinalilukanSlider.Value,
                    (float)GawasananSpinner.Value!,
                    (float)PakasPanukdananSpinner.Value!,
                    EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
                    (float)KalamdaganSlider.Value!);
                break;
        }
        
        PainsimaXSpinner.Value = (_isMandelbrot) ? -0.75m : 0m;
        
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private static class EscapeCriteria
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float EuclideanDist(float zRe, float zIm, float cRe, float cIm) => zRe * zRe + zIm * zIm;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // EuclideanDist = DeaneucliDist
        public static float DeaneucliDist(float zRe, float zIm, float cRe, float cIm) => zRe * zRe - zIm * zIm;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ManhattanDist(float zRe, float zIm, float cRe, float cIm) => 
            MathF.Abs(zRe) - MathF.Abs(zIm);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ChebyshevDist(float zRe, float zIm, float cRe, float cIm) => 
            MathF.Max(MathF.Abs(zRe), MathF.Abs(zIm));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float QuadraticDist(float zRe, float zIm, float cRe, float cIm) => 
            (zRe * zRe) + (zRe * zIm) + (zIm * zIm);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float PoincareMetric(float zRe, float zIm, float cRe, float cIm)
        {
            // From inverse hyperbolic tan version of the metric and using the ln version of arctanh
            float numerator = MathF.Sqrt(
                ((zRe - cRe) * (zRe - cRe)) 
                + ((zIm - cIm) * (zRe - cIm)) 
            );

            float denominator = MathF.Sqrt(
                ((1 - (zRe * cRe) + (zIm * cIm)) * (1 - (zRe * cRe) + (zIm * cIm)) ) 
                + (((zIm * cRe) - (zRe * cIm)) * ((zIm * cRe) - (zRe * cIm)))
            );

            float x = numerator / denominator;
            
            return MathF.Log(MathF.Abs((1 + x) / (1 - x)));
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Atan2(float zRe, float zIm, float cRe, float cIm) => MathF.Atan2(zIm, zRe);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Factorial(float zRe, float zIm, float cRe, float cIm)
        {
            float x = (zRe * zRe - zIm * zIm); // Using the real part of z^2 looks cooler
            
            // Stirling approximation sqrt(2pi * x) * (x / e) ** x
            return (x < 0)
                // Flip the sign of x to avoid NaN in Sqrt and others
                ? (1 / (MathF.Sqrt(2 * MathF.PI * MathF.Abs(x)) * MathF.Pow(MathF.Abs(MathF.Abs(x) / MathF.E), MathF.Abs(x))))
                  * (MathF.PI / MathF.Sin(MathF.PI * x))
                : MathF.Sqrt(2 * MathF.PI * x) * MathF.Pow(x / MathF.E, x);
        }
            
        
        // Need Math.Abs() in base because Math.Pow is actually using the exp version i.e. e^(y ln x)
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float XPowY(float zRe, float zIm, float cRe, float cIm) => MathF.Pow(Math.Abs(zRe), zIm);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float BCE(float zRe, float zIm, float cRe, float cIm) =>
            ((cRe * MathF.Log(MathF.Abs(zRe)) + (1 - cRe) * MathF.Log(MathF.Abs(1 - zRe)))
             + (cIm * MathF.Log(MathF.Abs(zIm)) + (1 - cIm) * MathF.Log(MathF.Abs(1 - zIm)))) * -0.5f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float KLDivergence(float zRe, float zIm, float cRe, float cIm) =>
            (cRe * (MathF.Log(MathF.Abs(cRe)) - MathF.Log(MathF.Abs(zRe))))
            + (cIm * (MathF.Log(MathF.Abs(cIm)) - MathF.Log(MathF.Abs(zIm))));
        

        [MethodImpl(MethodImplOptions.AggressiveInlining)]

        public static float HingeLoss(float zRe, float zIm, float cRe, float cIm) =>
            (MathF.Max(0, 1 - (cRe * zRe)) + MathF.Max(0, 1 - (cIm * zIm))) * 0.5f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ReLU(float zRe, float zIm, float cRe, float cIm) => MathF.Max(0, zRe * zRe - zIm * zIm);

        // Some TODO: Canberry Distance (need c and z), Zeta Function
    }

    private static readonly Dictionary<string, Func<float, float, float, float, float>> EscapeCriteriaLookup = new()
    {
        { "Euclidean", EscapeCriteria.EuclideanDist },
        { "Deaneucli", EscapeCriteria.DeaneucliDist },
        { "Manhattan", EscapeCriteria.ManhattanDist },
        { "Chebyshev", EscapeCriteria.ChebyshevDist },
        { "Quadratic", EscapeCriteria.QuadraticDist },
        { "Poincare", EscapeCriteria.PoincareMetric },
        { "Atan2", EscapeCriteria.Atan2 },
        { "Factorial", EscapeCriteria.Factorial },
        { "XPowY", EscapeCriteria.XPowY },
        { "BCE", EscapeCriteria.BCE },
        { "KL", EscapeCriteria.KLDivergence },
        { "Hinge", EscapeCriteria.HingeLoss },
        { "ReLU", EscapeCriteria.ReLU },
    };

    private void SangiphanZSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        SangiphanZ.Text = $"SangiphanZ: {newVal}";
        _lastLerpValue = Mandelbrot;
        
        MultiMandelJulia(
            (float)PainsimaXSpinner.Value!, 
            (float)PainsimaYSpinner.Value!,
            newVal,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SanginiphanZSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        SanginiphanZ.Text = $"SanginiphanZ: {newVal}";
        _lastLerpValue = Mandelbrot;
        
        MultiMandelJulia(
            (float)PainsimaXSpinner.Value!, 
            (float)PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            newVal,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void MandelbrotToJuliaLerpZSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        _lastLerpValue = (float)e.NewValue;
        
        MultiMandelJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanZSpinner.Value!,
            (float)SanginiphanZSpinner.Value!,
            (float)SangiphanCSpinner.Value!, 
            (float)SanginiphanCSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            _lastLerpValue,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!],
            (float)KalamdaganSlider.Value!);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
}