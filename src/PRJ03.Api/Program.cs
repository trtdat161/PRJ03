using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.OpenApi.Models;
using PRJ03.Api.Data;
using PRJ03.Api.Middleware;
using PRJ03.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddMvcOptions(options =>
    {
        var messages = options.ModelBindingMessageProvider;
        messages.SetMissingBindRequiredValueAccessor(field =>
            $"Trường '{field}' là bắt buộc.");
        messages.SetMissingKeyOrValueAccessor(() =>
            "Cặp dữ liệu phải có cả khóa và giá trị.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() =>
            "Nội dung yêu cầu không được để trống.");
        messages.SetValueMustNotBeNullAccessor(field =>
            $"Trường '{field}' không được để trống.");
        messages.SetAttemptedValueIsInvalidAccessor((value, field) =>
            $"Giá trị '{value}' không hợp lệ cho trường '{field}'.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value =>
            $"Giá trị '{value}' không hợp lệ.");
        messages.SetUnknownValueIsInvalidAccessor(field =>
            $"Giá trị của trường '{field}' không hợp lệ.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() =>
            "Giá trị gửi lên không hợp lệ.");
        messages.SetValueIsInvalidAccessor(value =>
            $"Giá trị '{value}' không hợp lệ.");
        messages.SetValueMustBeANumberAccessor(field =>
            $"Trường '{field}' phải là số.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() =>
            "Giá trị phải là số.");
    })
    .ConfigureApiBehaviorOptions(options =>
    {

        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors.Select(error =>
                    {
                        var errorMessage = error.ErrorMessage;
                        if (error.Exception is not null ||
                            string.IsNullOrWhiteSpace(errorMessage) ||
                            errorMessage.StartsWith("The ", StringComparison.Ordinal) ||
                            errorMessage.StartsWith("A ", StringComparison.Ordinal) ||
                            errorMessage.StartsWith("An ", StringComparison.Ordinal))
                        {
                            return "Dữ liệu JSON không đúng định dạng hoặc kiểu dữ liệu.";
                        }

                        return errorMessage;
                    })
                        .ToArray());

            return new BadRequestObjectResult(new
            {
                success = false,
                message = "Dữ liệu đầu vào không hợp lệ.",
                errors
            });
        };
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddScoped<ILoanService, LoanService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddSingleton(TimeProvider.System);

var jwt = builder.Configuration.GetSection("Jwt");
var jwtKey = Encoding.UTF8.GetBytes(jwt["Key"]!);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidIssuer = jwt["Issuer"],
            ValidAudience = jwt["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(jwtKey),
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();
app.UseDefaultFiles();
app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await DbInitializer.InitializeAsync(
    app.Services,
    app.Services.GetRequiredService<ILoggerFactory>());

app.Run();

public partial class Program
{
}
