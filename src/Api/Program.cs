using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using PruebaTecnica.Api.ErrorHandling;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Services;
using PruebaTecnica.Infrastructure;
using PruebaTecnica.Infrastructure.Persistence;
using PruebaTecnica.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IProductBulkLoadService, ProductBulkLoadService>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// Autenticación: la pipeline nativa de JwtBearer valida firma, emisor, audiencia y vencimiento.
var jwt = JwtOptions.FromConfiguration(builder.Configuration);
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.CreateSigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            // Por defecto .NET tolera 5 minutos de desfase de reloj, y un token vencido seguiría
            // sirviendo ese tiempo. Con un solo servidor que emite y valida no hace falta tolerancia.
            ClockSkew = TimeSpan.Zero
        };
    });

// Todo endpoint exige usuario autenticado salvo los marcados con [AllowAnonymous] (solo el login).
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

// CORS: el navegador bloquea las llamadas de la SPA (otro origen) salvo que la API lo permita.
// Política explícita: solo los orígenes listados en Cors:AllowedOrigins (por defecto el servidor de desarrollo de Vite).
// Nunca AllowAnyOrigin. Para varios orígenes en variable de entorno: Cors__AllowedOrigins__0, Cors__AllowedOrigins__1...
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() is { Length: > 0 } configured
    ? configured
    : ["http://localhost:5173"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .WithHeaders("Authorization", "Content-Type") // solo lo que usa la SPA
        .WithMethods("GET", "POST", "PUT", "DELETE"));
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Botón "Authorize" en Swagger UI: se pega el token del login y se envía como Bearer.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token obtenido en POST /Auth/login (sin la palabra Bearer)."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Migraciones automáticas y usuario semilla al arrancar.
await DatabaseInitializer.InitializeAsync(app.Services);

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// CORS antes de autenticar: la petición de preflight (OPTIONS) no lleva token y debe responderse aquí.
app.UseCors("Frontend");

app.UseAuthentication(); // primero identifica al usuario a partir del token...
app.UseAuthorization();  // ...y luego aplica las políticas

app.MapControllers();

app.Run();

// Necesario para que las pruebas de integración (WebApplicationFactory<Program>) puedan referenciar la clase Program,
// que con instrucciones de nivel superior es interna. No cambia el comportamiento de la API.
public partial class Program;
