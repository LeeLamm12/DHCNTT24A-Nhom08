using LabDesk.Application.Abstractions;
using LabDesk.Infrastructure;
using LabDesk.Infrastructure.Qr;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Infrastructure;

public class QrImageRendererDependencyInjectionTests
{
    [Fact]
    public void AddInfrastructure_ResolvesQrImageRendererAsSingletonAcrossScopes()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();

        var first = firstScope.ServiceProvider.GetRequiredService<IQrImageRenderer>();
        var second = secondScope.ServiceProvider.GetRequiredService<IQrImageRenderer>();

        Assert.IsType<QrImageRenderer>(first);
        Assert.Same(first, second);
    }
}
