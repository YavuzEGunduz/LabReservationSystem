using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using System.Globalization;
using LabReservationSystem.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var turkishCulture = new CultureInfo("tr-TR");

CultureInfo.DefaultThreadCurrentCulture = turkishCulture;
CultureInfo.DefaultThreadCurrentUICulture = turkishCulture;

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<AuditLogInterceptor>();
builder.Services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
    options.UseSqlServer(connectionString)
        .AddInterceptors(serviceProvider.GetRequiredService<AuditLogInterceptor>()));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
//Identity artık bizim application user modelimizi kullanacak.Projeye özel kullanıcı modelini ve rol desteğini Identity sistemine ekler.
builder.Services.AddDefaultIdentity<ApplicationUser>( options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>() 
    .AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<ReservationPlanner>();
builder.Services.AddScoped<EquipmentUnitAssignmentService>();
builder.Services.AddScoped<ReservationDisruptionService>();
builder.Services.AddHostedService<ReservationAutoCompletionService>();
builder.Services.AddHostedService<ReservationReminderService>();

var app = builder.Build();

//Uygulama açılırken eksik rolleri ve cihazı atanmamış rezervasyonları tamamlar.
using (var scope = app.Services.CreateScope())
{
    await IdentitySeeder.SeedRolesAsync(scope.ServiceProvider);

    if (app.Environment.IsDevelopment())
    {
        await IdentitySeeder.AssignRoleAsync(
            scope.ServiceProvider,
            "tester@test.com",
            "Admin");
    }

    await scope.ServiceProvider
        .GetRequiredService<EquipmentUnitAssignmentService>()
        .AssignMissingUnitsAsync();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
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

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
