using BenchmarkDotNet;
using BenchmarkDotNet.Running;

namespace TestMandelbrotSpeed;

class Program
{
    static void Main(string[] args)
    {
        // BenchmarkRunner.Run<MandelbrotTests>();
        // BenchmarkRunner.Run<AtanTests>();
        // BenchmarkRunner.Run<Atan2Tests>();
        // BenchmarkRunner.Run<LogTests>();
        // BenchmarkRunner.Run<GeneralizedMandelbrotTests>();
        BenchmarkRunner.Run<HypotTests>();
    }
}