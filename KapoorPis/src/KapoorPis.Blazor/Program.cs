using KapoorPis.Blazor.Auth;
using KapoorPis.Blazor.Components;
using KapoorPis.Client;
using KapoorPis.Client.Auth;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);

// Razor components (Blazor Server interactivity)
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddMudServices();

// Typed API clients
var apiBaseUrl = builder.Configuration.GetValue("Api:BaseUrl", "https://localhost:7080")!;
builder.Services.AddApiClients(apiBaseUrl);

// Authentication (JWT held in protected session storage)
builder.Services.AddScoped<ITokenStore, ProtectedStorageTokenStore>();
builder.Services.AddScoped<IAuthTokenProvider, TokenAuthProvider>();
builder.Services.AddScoped<JwtAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp =>
    sp.GetRequiredService<JwtAuthenticationStateProvider>());
builder.Services.AddScoped<AppAuthService>();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

// Endpoint-level authorization is disabled: the JWT lives in protected browser
// storage, so the server cannot authenticate a hard navigation. AuthorizeRouteView
// (Routes.razor) enforces [Authorize] inside the interactive circuit instead,
// and the API independently validates the JWT on every call.
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AllowAnonymous();

app.Run();
