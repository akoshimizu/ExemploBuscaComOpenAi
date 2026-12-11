using Mercado.Api.Data;
using Mercado.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Mercado")
    ?? throw new InvalidOperationException("Configure a string de conexão 'Mercado'.");
builder.Services.AddDbContext<MercadoDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddHostedService<AplicarMigrations>();
builder.Services.AddScoped<IProdutoBuscaRepository, ProdutoBuscaRepository>();
builder.Services.AddHttpClient<IBuscaService, BuscaService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();

public partial class Program;
