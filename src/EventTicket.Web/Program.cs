using EventTicket.Application;
using EventTicket.Application.Interfaces;
using EventTicket.Infrastructure;
using EventTicket.Web;
using EventTicket.Web.Filters;
using Microsoft.AspNetCore.Mvc;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Logs go to the console and a daily file; see the Serilog section in appsettings.json.
builder.Services.AddSerilog(logger => logger.ReadFrom.Configuration(builder.Configuration));

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<FluentValidationFilter>();
});
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAppUrls(builder.Configuration);
builder.Services.AddSingleton<IAppLinks, AppLinks>();
builder.Services.AddProblemDetails();
builder.Services.AddApiDocumentation();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

// Configure the HTTP request pipeline.
// One log line per request. It has the path but not the query string, which can contain personal data.
app.UseSerilogRequestLogging();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// API errors are returned as ProblemDetails, website errors as HTML pages.
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    api =>
    {
        api.UseExceptionHandler();
        api.UseStatusCodePages();
    });
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    web => web.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}"));

app.UseHttpsRedirection();

// Format dates and prices the same way whatever the server or browser language is.
app.UseRequestLocalization("en-US");

// MapStaticAssets only knows files that existed at build time, so uploaded images are served separately.
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/uploads"),
    uploads => uploads.UseStaticFiles());

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapApiDocumentation();
}

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
