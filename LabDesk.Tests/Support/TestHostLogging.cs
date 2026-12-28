using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace LabDesk.Tests.Support;

internal static class TestHostLogging
{
    public static void DisableProviders(IWebHostBuilder builder) =>
        builder.ConfigureLogging(logging => logging.ClearProviders());
}
