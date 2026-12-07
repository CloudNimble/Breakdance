using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    [TestClass]
    public class DependencyInjectionTestHelpersTests
    {

#if NET11_0
        private const string TargetFramework = "net11.0";
#else
        private const string TargetFramework = "net10.0";
#endif

        [TestMethod]
        public void DependencyInjection_ServiceCollection_WritesCorrectly()
        {
            var collection = GetServiceCollection();
            var result = collection.GetContainerContentsLog();
            result.Should().NotBeNullOrWhiteSpace();

            var baseline = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, PublicApiBaselineHelpers.BaselinesFolderName, "ServiceCollection.txt"));
            result.Should().Be(baseline, "if the change is intentional, regenerate baselines with 'dotnet breakdance generate'");
        }

        [TestMethod]
        public void DependencyInjection_HostBuilder_WritesCorrectly()
        {
            var host = GetSimpleMessageBusHost();
            var result = host.GetContainerContentsLog();
            result.Should().NotBeNullOrWhiteSpace();

            var baseline = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, PublicApiBaselineHelpers.BaselinesFolderName, TargetFramework, "HostBuilder.txt"));
            // The logging registrations depend on the platform; the baseline is written on Windows.
            WithoutPlatformLogging(result).Should().Be(WithoutPlatformLogging(baseline), "if the change is intentional, regenerate baselines with 'dotnet breakdance generate'");
        }

        [BreakdanceBaseline]
        public async Task WriteServiceCollectionOutputLog_Async(string projectPath)
        {
            var collection = GetServiceCollection();
            var result = collection.GetContainerContentsLog();
            var fullPath = Path.Combine(projectPath, PublicApiBaselineHelpers.BaselinesFolderName, "ServiceCollection.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, result);
            await Task.FromResult(0);
        }

        [BreakdanceBaseline(PerTfm = true)]
        public void WriteHostBuilderOutputLog(string projectPath, string tfm)
        {
            var host = GetSimpleMessageBusHost();
            var result = host.GetContainerContentsLog();
            var fullPath = Path.Combine(projectPath, PublicApiBaselineHelpers.BaselinesFolderName, tfm, "HostBuilder.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, result);
        }

        private ServiceCollection GetServiceCollection()
        {
            var collection = new ServiceCollection();
            collection.AddSingleton<SomeEventArgs>();
            collection.AddScoped<SomeStringList>();
            return collection;
        }

        private IHostBuilder GetSimpleMessageBusHost()
        {
            var builder = Host.CreateDefaultBuilder();
            builder
                // RWM: Configure the services before you call Use____QueueProcessor so that the assembly is loaded into memory before the Reflection happens.
                .ConfigureServices((hostContext, services) =>
                {
                    Console.WriteLine($"SimpleMessageBus starting in the {hostContext.HostingEnvironment.EnvironmentName} Environment");
                    //RWM: There could be scope issues here. Need to discuss further.
                })
                .UseAzureStorageQueueMessagePublisher()
                .UseAzureStorageQueueProcessor()
                .UseOrderedMessageDispatcher()
                .ConfigureLogging((context, b) =>
                {
                    b.SetMinimumLevel(LogLevel.Debug);
                    b.AddConsole();

                    Console.WriteLine($"Queue ConnectionString:  {context.Configuration["AzureStorageQueueOptions:StorageConnectionString"]}");
                    Console.WriteLine($"WebJob ConnectionString: {context.Configuration["ConnectionStrings:AzureWebJobsStorage"]}");
                });

            builder.Build();
            return builder;
        }

        /// <summary>
        /// Removes the lines of a container log that differ between Windows, Linux and macOS.
        /// </summary>
        /// <param name="log">The container log.</param>
        /// <returns>The log without those lines, with <c>\n</c> line endings.</returns>
        /// <remarks>
        /// Microsoft.Extensions.Hosting registers the Event Log logger only on Windows. The log shows one registration per
        /// service type, the last, so the <c>ILoggerProvider</c> line names the Event Log provider on Windows and the
        /// EventSource provider elsewhere.
        /// </remarks>
        private static string WithoutPlatformLogging(string log) =>
            string.Join("\n", log.Replace("\r\n", "\n").Split('\n').Where(line => !line.Contains("EventLog", StringComparison.Ordinal)
                && !line.Contains("ServiceType: Microsoft.Extensions.Logging.ILoggerProvider ", StringComparison.Ordinal)));

    }
}
