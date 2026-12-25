using CardDemo.BuildingBlocks.Auth;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

if (!string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
{
    builder.Services.AddCardDemoJwtAuth(builder.Configuration);
}

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapHealthChecks("/health");
app.MapReverseProxy();

app.Run();
