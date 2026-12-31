using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using WarehouseNav.Web;
using WarehouseNav.Web.Services;
using WarehouseNav.Web.Positioning;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped<AuthStateService>();
builder.Services.AddScoped<NavigationHeaderState>();
builder.Services.AddScoped<JwtAuthorizationMessageHandler>();

builder.Services.AddScoped(sp =>
{
    var authHandler = sp.GetRequiredService<JwtAuthorizationMessageHandler>();
    authHandler.InnerHandler = new HttpClientHandler();
    var apiBase = builder.Configuration["ApiBaseUrl"] ?? builder.HostEnvironment.BaseAddress;
    return new HttpClient(authHandler) { BaseAddress = new Uri(apiBase) };
});

builder.Services.AddScoped<WarehouseApiClient>();
builder.Services.AddScoped<WarehouseHubClient>();
builder.Services.AddScoped<QrCameraPositionProvider>();
builder.Services.AddScoped<KeyboardWedgeScannerProvider>();
builder.Services.AddScoped<SimulatedWalkPositionProvider>();

var host = builder.Build();

var authState = host.Services.GetRequiredService<AuthStateService>();
await authState.InitializeAsync();

await host.RunAsync();