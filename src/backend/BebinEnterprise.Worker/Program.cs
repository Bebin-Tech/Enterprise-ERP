using Microsoft.Extensions.Hosting;

// Host foundation. Business jobs and Hangfire arrive with authorized workflows.
var builder = Host.CreateApplicationBuilder(args);
await builder.Build().RunAsync();
