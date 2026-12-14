using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Running;


namespace benchmarks;

public class Program {
  public static void Main(string[] args) {
    var config = ManualConfig
                 .Create(DefaultConfig.Instance)
                 .AddDiagnoser(
                     new MemoryDiagnoser(new MemoryDiagnoserConfig(true)))
                 .WithOptions(ConfigOptions.DisableOptimizationsValidator);

    if (args.Length > 0) {
      BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
    } else {
      BenchmarkRunner.Run<EndiannessComparison>(config);
    }
  }
}