var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "API Gateway", Version = "v1" });
});

var app = builder.Build();

var productsApiUrl = app.Configuration["Services__ProductsAPI"] ?? "http://localhost:5001";
var ordersApiUrl = app.Configuration["Services__OrdersAPI"] ?? "http://localhost:5002";

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/api/products", async (IHttpClientFactory factory) =>
{
    var client = factory.CreateClient();
    var response = await client.GetAsync($"{productsApiUrl}/api/products");
    var content = await response.Content.ReadAsStringAsync();
    return Results.Content(content, "application/json");
});

app.MapGet("/api/products/{id}", async (int id, IHttpClientFactory factory) =>
{
    var client = factory.CreateClient();
    var response = await client.GetAsync($"{productsApiUrl}/api/products/{id}");
    var content = await response.Content.ReadAsStringAsync();
    return response.IsSuccessStatusCode
        ? Results.Content(content, "application/json")
        : Results.NotFound();
});

app.MapGet("/api/orders", async (IHttpClientFactory factory) =>
{
    var client = factory.CreateClient();
    var response = await client.GetAsync($"{ordersApiUrl}/api/orders");
    var content = await response.Content.ReadAsStringAsync();
    return Results.Content(content, "application/json");
});

app.MapPost("/api/orders", async (HttpRequest request, IHttpClientFactory factory) =>
{
    var client = factory.CreateClient();
    var body = await new StreamReader(request.Body).ReadToEndAsync();
    var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
    var response = await client.PostAsync($"{ordersApiUrl}/api/orders", content);
    var responseContent = await response.Content.ReadAsStringAsync();
    return response.IsSuccessStatusCode
        ? Results.Content(responseContent, "application/json")
        : Results.BadRequest(responseContent);
});

app.Run();