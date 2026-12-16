using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Services;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddLocalization();
builder.Services.Configure<RequestLocalizationOptions>(WebApplication1.Shared.Configure);
builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient("mock", c => c.BaseAddress = new Uri(builder.Configuration["MockService:BaseUrl"]!));
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite("Data Source=billpayment.db"));
builder.Services.AddScoped<CardValidator>();
builder.Services.AddScoped<ReceiptService>();
var app = builder.Build();
app.UseRequestLocalization();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
