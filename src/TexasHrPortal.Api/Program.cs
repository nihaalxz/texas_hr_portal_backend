using System;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TexasHrPortal.Api.Middleware;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Domain.Entities;
using TexasHrPortal.Infrastructure;
using TexasHrPortal.Infrastructure.Data;
using TexasHrPortal.Infrastructure.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Texas HR Portal API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using Bearer scheme."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHrInfrastructure(builder.Configuration);

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var keyBytes = Encoding.UTF8.GetBytes(jwtOptions.Key);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireHrReader", policy =>
        policy.RequireRole("hr_admin", "hr_manager", "hr_viewer"));
    options.AddPolicy("RequireHrWriter", policy =>
        policy.RequireRole("hr_admin", "hr_manager"));
    options.AddPolicy("RequireHrAdmin", policy =>
        policy.RequireRole("hr_admin"));
});

builder.Services.AddHealthChecks();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(
                "http://localhost:8004",
                "http://localhost:5174",
                "http://127.0.0.1:8004",
                "https://hr.texastravels.cloud")
            .SetIsOriginAllowed(_ => true)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
    if (db.Database.IsSqlite())
    {
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw(@"
            CREATE TABLE IF NOT EXISTS hr_leave_requests (
                Id INTEGER NOT NULL CONSTRAINT PK_hr_leave_requests PRIMARY KEY AUTOINCREMENT,
                PortalType TEXT NOT NULL,
                PortalUserId INTEGER NOT NULL,
                SalaryProfileId INTEGER NULL,
                StaffName TEXT NOT NULL,
                StaffEmail TEXT NOT NULL,
                EmployeeCode TEXT NOT NULL,
                LeaveType TEXT NOT NULL,
                DurationType TEXT NOT NULL,
                HalfDaySession TEXT NULL,
                StartDate TEXT NOT NULL,
                EndDate TEXT NOT NULL,
                TotalDays TEXT NOT NULL,
                Description TEXT NOT NULL,
                Status TEXT NOT NULL,
                DeductFromWallet INTEGER NOT NULL,
                WalletAdjustmentType TEXT NULL,
                WalletImpactAmount TEXT NOT NULL,
                WalletTransactionId INTEGER NULL,
                WalletPostedAt TEXT NULL,
                ReviewedByUserId INTEGER NULL,
                ReviewedByName TEXT NULL,
                ReviewRemarks TEXT NULL,
                ReviewedAt TEXT NULL,
                CreatedByUserId INTEGER NOT NULL,
                CreatedByName TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_hr_leave_requests_PortalType_PortalUserId ON hr_leave_requests (PortalType, PortalUserId);
            CREATE INDEX IF NOT EXISTS IX_hr_leave_requests_Status ON hr_leave_requests (Status);
            CREATE TABLE IF NOT EXISTS hr_leave_proofs (
                Id INTEGER NOT NULL CONSTRAINT PK_hr_leave_proofs PRIMARY KEY AUTOINCREMENT,
                LeaveRequestId INTEGER NOT NULL,
                FileName TEXT NOT NULL,
                StoredRelativePath TEXT NOT NULL,
                ContentType TEXT NOT NULL,
                SizeBytes INTEGER NOT NULL,
                UploadedAt TEXT NOT NULL,
                CONSTRAINT FK_hr_leave_proofs_hr_leave_requests_LeaveRequestId FOREIGN KEY (LeaveRequestId) REFERENCES hr_leave_requests (Id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS IX_hr_leave_proofs_LeaveRequestId ON hr_leave_proofs (LeaveRequestId);
            CREATE TABLE IF NOT EXISTS hr_staff_reminders (
                Id INTEGER NOT NULL CONSTRAINT PK_hr_staff_reminders PRIMARY KEY AUTOINCREMENT,
                TargetScope TEXT NOT NULL,
                PortalType TEXT NULL,
                PortalUserId INTEGER NULL,
                StaffName TEXT NOT NULL,
                StaffEmail TEXT NOT NULL,
                EmployeeCode TEXT NOT NULL,
                Title TEXT NOT NULL,
                Category TEXT NOT NULL,
                Description TEXT NOT NULL,
                Frequency TEXT NOT NULL,
                DueDayOfMonth INTEGER NULL,
                NextDueDate TEXT NOT NULL,
                RemindDaysBefore INTEGER NOT NULL,
                IsActive INTEGER NOT NULL,
                CreatedByUserId INTEGER NOT NULL,
                CreatedByName TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_hr_staff_reminders_Scope_Portal_User ON hr_staff_reminders (TargetScope, PortalType, PortalUserId);
            CREATE INDEX IF NOT EXISTS IX_hr_staff_reminders_IsActive ON hr_staff_reminders (IsActive);
            CREATE TABLE IF NOT EXISTS hr_staff_reminder_completions (
                Id INTEGER NOT NULL CONSTRAINT PK_hr_staff_reminder_completions PRIMARY KEY AUTOINCREMENT,
                ReminderId INTEGER NOT NULL,
                PortalType TEXT NOT NULL,
                PortalUserId INTEGER NOT NULL,
                StaffName TEXT NOT NULL,
                StaffEmail TEXT NOT NULL,
                PeriodYear INTEGER NOT NULL,
                PeriodMonth INTEGER NOT NULL,
                CompletedByUserId INTEGER NOT NULL,
                CompletedByName TEXT NOT NULL,
                CompletedAt TEXT NOT NULL,
                Notes TEXT NULL,
                CONSTRAINT FK_hr_staff_reminder_completions_ReminderId FOREIGN KEY (ReminderId) REFERENCES hr_staff_reminders (Id) ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_hr_staff_reminder_completions_UniqueCycle ON hr_staff_reminder_completions (ReminderId, PortalType, PortalUserId, PeriodYear, PeriodMonth);
        ");
    }
    else
    {
        db.Database.Migrate();
    }

    var bootstrapEnabled = builder.Configuration.GetValue<bool>("Bootstrap:Enabled");
    if (bootstrapEnabled && !db.Users.Any())
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var email = (builder.Configuration["Bootstrap:Email"] ?? "hr@texastravels.com").Trim().ToLowerInvariant();
        var name = builder.Configuration["Bootstrap:Name"] ?? "HR Administrator";
        var password = builder.Configuration["Bootstrap:Password"] ?? "HrAdmin@2026!";

        db.Users.Add(new HrUser
        {
            Name = name,
            Email = email,
            PasswordHash = hasher.HashPassword(password),
            Role = "hr_admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        db.SaveChanges();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program { }
