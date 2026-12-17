# About
Under construction; the idea is to make every part of Mandelbrot and Julia (coefficients, exponents, escape criteria, escape criteria coefficient, and smooth transitions in between Mandelbrot/Julia/X-Set and everything
in-between) customizable. It uses a much more generalized formula of az^p + bc^q + g where everything is a complex number. It is then rendered in Vue with C# (via C#-JavaScript interop), powered with a CPU renderer (C# SIMD 
Intrinsics), making use of WebAssembly when C# is compiled.

<img width="1290" height="705" alt="image" src="https://github.com/user-attachments/assets/6be03421-6346-4052-b340-64ad987f203d" />

*Working prototype in C# Avalonia. Uses experimental Bisaya coinages (made by me) for fractal terms.*

# Progress
40% complete :tada:. The other half is designing the frontend, hooking the C#-JavaScript interop, and streamlining the C# code. 

## The Renderer
- [x] Researching the math behind fractals
- [x] Researching how to make it fast with C# SIMD
- [x] Implementation of the basic escape time algorithm
- [x] Gradually shape the algorithm to a generalized formula
- [x] Implement "fast math" techniques using C# with the help of LolRemez approximation algorithm after researching with Gemini
- [x] Made a working prototype to prove the idea works :tada:

## The Frontend
- [x] Made a basic reusable slider
- [ ] Make proper HTML tabs
- [ ] Layout the screen and the "Pagtabok" blending sliders
- [ ] Make the logo

## The Backend
- [ ] Streamline C# code
- [ ] Interop time

## Polishing
- [ ] Edge case cleanup
- [ ] Responsive site
- [ ] Deploy to Vercel
