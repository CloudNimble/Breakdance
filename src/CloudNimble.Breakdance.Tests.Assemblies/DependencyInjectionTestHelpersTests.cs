using CloudNimble.Breakdance.Assemblies;
using CloudNimble.Breakdance.Tests.Assemblies.Fixtures;
using CloudNimble.Breakdance.Tests.Assemblies.SampleApis;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies
{

    [TestClass]
    public partial class DependencyInjectionTestHelpersTests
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

        [TestMethod]
        public void DependencyInjection_HostBuilder_GetAllServiceDescriptors_NotAHostBuilder_Throws()
        {
            var builder = new DelegatingHostBuilder();
            using var host = builder.Build();

            Action act = () => builder.GetAllServiceDescriptors();

            act.Should().Throw<NotSupportedException>().WithMessage($"Type '{typeof(DelegatingHostBuilder).FullName}' is not supported!");
        }

        [TestMethod]
        public void DependencyInjection_HostBuilder_GetAllServiceDescriptors_NullBuilder_Throws()
        {
            Action act = () => ((IHostBuilder)null).GetAllServiceDescriptors();

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("builder");
        }

        [TestMethod]
        public void DependencyInjection_HostBuilder_GetAllServiceDescriptors_HostNotBuilt_Throws()
        {
            var builder = new HostBuilder();

            Action act = () => builder.GetAllServiceDescriptors();

            act.Should().Throw<InvalidOperationException>().WithMessage("The host has not been built*");
        }

        [TestMethod]
        public void DependencyInjection_HostBuilder_GetContainerContentsLog_NotAHostBuilder_Throws()
        {
            var builder = new DelegatingHostBuilder();
            using var host = builder.Build();

            Action act = () => builder.GetContainerContentsLog();

            act.Should().Throw<NotSupportedException>().WithMessage($"Type '{typeof(DelegatingHostBuilder).FullName}' is not supported!");
        }

        [TestMethod]
        public void DependencyInjection_HostBuilder_GetContainerContentsLog_NullBuilder_Throws()
        {
            Action act = () => ((IHostBuilder)null).GetContainerContentsLog();

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("hostBuilder");
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetAllServiceDescriptors_ReturnsLastDescriptorPerServiceType()
        {
            var collection = new ServiceCollection();
            collection.AddSingleton<MemberAccessBase>();
            collection.AddScoped<MemberAccessBase, MemberAccessDerived>();
            collection.AddTransient<DisposalTrackingService>();
            using var provider = collection.BuildServiceProvider();

            var descriptors = provider.GetAllServiceDescriptors();

            descriptors.Keys.Should().BeEquivalentTo(new[] { typeof(MemberAccessBase), typeof(DisposalTrackingService) });
            descriptors[typeof(MemberAccessBase)].Should().BeSameAs(collection[1]);
            descriptors[typeof(MemberAccessBase)].Lifetime.Should().Be(ServiceLifetime.Scoped);
            descriptors[typeof(MemberAccessBase)].ImplementationType.Should().Be(typeof(MemberAccessDerived));
            descriptors[typeof(DisposalTrackingService)].Should().BeSameAs(collection[2]);
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetAllServiceDescriptors_NoRegistrations_ReturnsEmpty()
        {
            using var provider = new ServiceCollection().BuildServiceProvider();

            provider.GetAllServiceDescriptors().Should().BeEmpty();
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetAllServiceDescriptors_Scope_ReturnsTheDescriptorsOfItsContainer()
        {
            var collection = new ServiceCollection();
            collection.AddScoped<DisposalTrackingService>();
            using var provider = collection.BuildServiceProvider();
            using var scope = provider.CreateScope();

            var descriptors = scope.ServiceProvider.GetAllServiceDescriptors();

            descriptors.Should().BeEquivalentTo(provider.GetAllServiceDescriptors());
            descriptors[typeof(DisposalTrackingService)].Should().BeSameAs(collection[0]);
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetContainerContentsLog_Scope_MatchesItsContainer()
        {
            var collection = new ServiceCollection();
            collection.AddScoped<DisposalTrackingService>();
            using var provider = collection.BuildServiceProvider();
            using var scope = provider.CreateScope();

            scope.ServiceProvider.GetContainerContentsLog().Should().Be(provider.GetContainerContentsLog()).And.Contain(nameof(DisposalTrackingService));
        }
        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetAllServiceDescriptors_UnsupportedProvider_Throws()
        {
            using var provider = new ServiceContainer();

            Action act = () => provider.GetAllServiceDescriptors();

            act.Should().Throw<NotSupportedException>().WithMessage("Type 'System.ComponentModel.Design.ServiceContainer' is not supported!");
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetAllServiceDescriptors_NullProvider_Throws()
        {
            Action act = () => ((IServiceProvider)null).GetAllServiceDescriptors();

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("provider");
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetContainerContentsLog_WritesOneLinePerService()
        {
            var collection = new ServiceCollection();
            collection.AddSingleton<DisposalTrackingService>();
            using var provider = collection.BuildServiceProvider();
            var typeName = typeof(DisposalTrackingService).FullName;

            var result = provider.GetContainerContentsLog();

            result.Should().Be($"Lifetime: Singleton  |  ServiceType: {typeName}  |  ImplementationType: {typeName}  |  ImplementationFactory: None\n");
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetContainerContentsLog_NoRegistrations_ReturnsEmptyString()
        {
            using var provider = new ServiceCollection().BuildServiceProvider();

            provider.GetContainerContentsLog().Should().BeEmpty();
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetContainerContentsLog_UnsupportedProvider_Throws()
        {
            using var provider = new ServiceContainer();

            Action act = () => provider.GetContainerContentsLog();

            act.Should().Throw<NotSupportedException>().WithMessage("Type 'System.ComponentModel.Design.ServiceContainer' is not supported!");
        }

        [TestMethod]
        public void DependencyInjection_ServiceProvider_GetContainerContentsLog_NullProvider_Throws()
        {
            Action act = () => ((IServiceProvider)null).GetContainerContentsLog();

            act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("provider");
        }

        [TestMethod]
        public void DependencyInjection_ServiceDescriptors_ToDetailedString_NullList_ReturnsEmptyString()
        {
            ((List<ServiceDescriptor>)null).ToDetailedString().Should().BeEmpty();
        }

        [TestMethod]
        public void DependencyInjection_ServiceDescriptors_ToDetailedString_EmptyList_ReturnsEmptyString()
        {
            new List<ServiceDescriptor>().ToDetailedString().Should().BeEmpty();
        }

        [TestMethod]
        public void DependencyInjection_ServiceDescriptors_ToDetailedString_PadsColumnsToTheLongestValue()
        {
            var list = new List<ServiceDescriptor>
            {
                ServiceDescriptor.Scoped<IDisposable, DisposalTrackingService>(),
                ServiceDescriptor.Transient<MemberAccessBase>(_ => new MemberAccessDerived()),
            };
            var longestService = typeof(MemberAccessBase).FullName;
            var longestImplementation = typeof(DisposalTrackingService).FullName;

            var lines = list.ToDetailedString().Split('\n');

            lines.Should().HaveCount(3);
            lines[0].Should().Be($"Lifetime: Scoped     |  ServiceType: {"System.IDisposable".PadRight(longestService.Length)}  |  ImplementationType: {longestImplementation}  |  ImplementationFactory: None");
            lines[1].Should().StartWith($"Lifetime: Transient  |  ServiceType: {longestService}  |  ImplementationType: {"None".PadRight(longestImplementation.Length)}  |  ImplementationFactory: ");
            lines[1].Should().NotEndWith("ImplementationFactory: None");
            lines[2].Should().BeEmpty();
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
