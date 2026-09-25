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

    private static float cachedCRe;
    private static float cachedCIm;
    
    public MainWindow()
    {
        InitializeComponent();

        MyImageControl.Source = _bitmap;
        NaiveJulia((float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            1,
            1);
    }

    private unsafe void NaiveJulia(
        float offsetX, 
        float offsetY, 
        float cRe, 
        float cIm,
        float alpha,
        float beta,
        float zoom = 1.0f, 
        int maxIterations = 100,
        float escapeThreshold = 4.0f,
        float criteriaCoeff = 1,
        Func<float, float, float>? criteria = null)
    {
        criteria ??= EscapeCriteria.EuclideanDist;
        cachedCRe = cRe;
        cachedCIm = cIm;
        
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
                
                float zRe = re;
                float zIm = im;
                int iteration = 0;
                
                while ((criteriaCoeff * criteria(zRe, zIm) <= escapeThreshold) && iteration < maxIterations)
                {
                    float zReNext = (alpha * zRe * zRe) - (alpha * zIm * zIm) + (beta * cRe);
                    zIm = 2.0f * alpha * zRe * zIm + (beta * cIm);
                    zRe = zReNext;
                    iteration++;
                }
                
                byte colorVal = (byte)((float)iteration / maxIterations * 255f);
                
                uint color = (iteration == maxIterations) 
                    ? 0xFF000000  // Core (black inside set)
                    : ToRgbaHex(colorVal, colorVal, colorVal);
                
                ptr[(int)py * stride + px] = color;
            }
        });
    }
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint ToRgbaHex(byte r, byte g, byte b, byte a = 255)
    {
        return ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
    }

    private void PagkaduolSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue;
        Pagkaduol.Text = $"Pagkaduol: 10^-{newVal:F}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!, 
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!,
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, newVal), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]
        );
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SangiphanSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        Sangiphan.Text = $"Sangiphan: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            newVal, 
            (float)SanginiphanSpinner.Value!,
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SanginiphanSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        Sanginiphan.Text = $"Sanginiphan: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            newVal, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void KinalilukanSlider_OnValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        int newVal = (int)e.NewValue;
        Kinalilukan.Text = $"Kinalilukan: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            newVal,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PainsimaXSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PainsimaX.Text = $"Painsima-X: {newVal}";
        NaiveJulia(
            newVal, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PainsimaYSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PainsimaY.Text = $"Painsima-Y: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            newVal,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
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

        NaiveJulia((float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!,
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value),
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void PakasASpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PakasA.Text = $"PakasA: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            newVal,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    

    private void PakasBSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PakasB.Text = $"PakasB: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            newVal,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void GawasananSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        Gawasanan.Text = $"Gawasanan: {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            newVal,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private void SelectingItemsControl_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PanukdananComboBox?.SelectedItem is not ComboBoxItem selectedItem) return;
        
        string tag = selectedItem.Tag!.ToString()!;
        
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            (float)PakasPanukdananSpinner.Value!,
            EscapeCriteriaLookup[tag]);
        
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }
    
    private void PakasPanukdananSpinner_OnValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        float newVal = (float)e.NewValue!;
        PakasPanukdanan.Text = $"Pakas (Panukdanan): {newVal}";
        NaiveJulia(
            (float) PainsimaXSpinner.Value!, 
            (float) PainsimaYSpinner.Value!,
            (float)SangiphanSpinner.Value!, 
            (float)SanginiphanSpinner.Value!, 
            (float)PakasASpinner.Value!,
            (float)PakasBSpinner.Value!,
            MathF.Pow(10, (float)PagkaduolSlider.Value), 
            (int)KinalilukanSlider.Value,
            (float)GawasananSpinner.Value!,
            newVal,
            EscapeCriteriaLookup[((ComboBoxItem)PanukdananComboBox.SelectedItem!).Tag!.ToString()!]);
        Dispatcher.UIThread.Post(MyImageControl.InvalidateVisual);
    }

    private static class EscapeCriteria
    {
        private static Random _random = new();
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float EuclideanDist(float zRe, float zIm) => zRe * zRe + zIm * zIm;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // EuclideanDist = DeaneucliDist
        public static float DeaneucliDist(float zRe, float zIm) => zRe * zRe - zIm * zIm;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ManhattanDist(float zRe, float zIm) => MathF.Abs(zRe) - MathF.Abs(zIm);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ChebyshevDist(float zRe, float zIm) => MathF.Max(MathF.Abs(zRe), MathF.Abs(zIm));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float QuadraticDist(float zRe, float zIm) => (zRe * zRe) + (zRe * zIm) + (zIm * zIm);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float PoincareMetric(float zRe, float zIm)
        {
            // From inverse hyperbolic tan version of the metric and using the ln version of arctanh
            float numerator = MathF.Sqrt(
                ((zRe - cachedCRe) * (zRe - cachedCRe)) 
                + ((zIm - cachedCIm) * (zRe - cachedCIm)) 
            );

            float denominator = MathF.Sqrt(
                ((1 - (zRe * cachedCRe) + (zIm * cachedCIm)) * (1 - (zRe * cachedCRe) + (zIm * cachedCIm)) ) 
                + (((zIm * cachedCRe) - (zRe * cachedCIm)) * ((zIm * cachedCRe) - (zRe * cachedCIm)))
            );

            float x = numerator / denominator;
            
            return MathF.Log(MathF.Abs((1 + x) / (1 - x)));
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Atan2(float zRe, float zIm) => MathF.Atan2(zIm, zRe);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Factorial(float zRe, float zIm)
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
        public static float XPowY(float zRe, float zIm) => MathF.Pow(Math.Abs(zRe), zIm);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float BCE(float zRe, float zIm) =>
            ((cachedCRe * MathF.Log(MathF.Abs(zRe)) + (1 - cachedCRe) * MathF.Log(MathF.Abs(1 - zRe)))
             + (cachedCIm * MathF.Log(MathF.Abs(zIm)) + (1 - cachedCIm) * MathF.Log(MathF.Abs(1 - zIm)))) * -0.5f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float KLDivergence(float zRe, float zIm) =>
            (cachedCRe * (MathF.Log(MathF.Abs(cachedCRe)) - MathF.Log(MathF.Abs(zRe))))
            + (cachedCIm * (MathF.Log(MathF.Abs(cachedCIm)) - MathF.Log(MathF.Abs(zIm))));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]

        public static float HingeLoss(float zRe, float zIm) =>
            (MathF.Max(0, 1 - (cachedCRe * zRe)) + MathF.Max(0, 1 - (cachedCIm * zIm))) * 0.5f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ReLU(float zRe, float zIm) => MathF.Max(0, zRe * zRe - zIm * zIm);

        // Some TODO: Canberry Distance (need c and z), Zeta Function
    }

    private static readonly Dictionary<string, Func<float, float, float>> EscapeCriteriaLookup = new()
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
}