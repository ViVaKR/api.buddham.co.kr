using Buddham.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);

// * 1 Data Protection
builder.Services.AddCommonDataProtection(builder.Configuration, builder.Environment, builder.Logging);

// * 2 인프라
builder.Services.AddInfrastructureConfigs(builder.Configuration);

// * 3 컨트롤러
builder.Services.AddControllerServices();

// * 4. Identity
builder.Services.AddIdentityConfiguration();

// * 5 JWT Authentication
builder.Services.AddJwtAuthentication(builder.Configuration);

// * 6. Ai Vector
builder.Services.AddAiServices(builder.Configuration);

// * 7 Business Logic
builder.Services.AddBusinessService(builder.Configuration);

// * 8 PostgreSQL Database
builder.Services.AddDatabases(builder.Configuration);

// * 9 Redis
builder.Services.AddRedisCaching(builder.Configuration);

var app = builder.Build();

app.UseBuddhamMiddlewares();

app.MapControllers();

app.UseCommonHealthChecks();

await app.RunAsync();
