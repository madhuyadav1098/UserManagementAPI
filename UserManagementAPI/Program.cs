using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Global Exception Handling Middleware
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features
            .Get<IExceptionHandlerFeature>()?.Error;

        app.Logger.LogError(
            exception,
            "An unexpected error occurred."
        );

        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/problem+json";

        var errorResponse = new
        {
            Type = "about:blank",
            Title = "Internal Server Error",
            Status = 500,
            Detail = "An unexpected server error occurred.",
            Instance = context.Request.Path.ToString()
        };

        await context.Response.WriteAsJsonAsync(errorResponse);
    });
});

// Token-Based Authentication Middleware
app.Use(async (context, next) =>
{
    // Allow requests without authentication for now
    // only if they are not accessing protected endpoints

    var token = context.Request.Headers["Authorization"].FirstOrDefault();

    if (token == null || token != "Bearer MySecretToken123")
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "Unauthorized. Invalid or missing token."
        });

        return;
    }
    await next();
});

// Request and Response Logging Middleware
app.Use(async (context, next) =>
{
    var logger = app.Logger;

    logger.LogInformation(
        "Incoming Request: {Method} {Path}",
        context.Request.Method,
        context.Request.Path
    );

    var stopwatch = System.Diagnostics.Stopwatch.StartNew();

    try
    {
        await next();
    }
    finally
    {
        stopwatch.Stop();

        logger.LogInformation(
            "Outgoing Response: {Method} {Path} | Status Code: {StatusCode} | Execution Time: {ElapsedMilliseconds} ms",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            stopwatch.ElapsedMilliseconds
        );
    }
});

// In-memory list
var users = new List<User>
{
    new User { Username = "user1", UserAge = 28 },
    new User { Username = "user2", UserAge = 25 }
};

//Lock Object 
var userLock = new object();

// Get all Users
app.MapGet("/users", () =>
{
    try
    {
        lock (userLock)
        {
            return Results.Ok(
              users.Select(u => new User
              {
                  Username = u.Username,
                  UserAge = u.UserAge
              }).ToList());
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Error retrieving users.");
        return Results.Problem("An error occurred while retrieving users.");
    }
});

// Get user by Username
app.MapGet("/users/{username}", (string username) =>
{
    try
    {
        lock (userLock)
        {
            // Checking existing Username
            var user = users.FirstOrDefault(
                u => u.Username.Equals(
                    username,
                    StringComparison.OrdinalIgnoreCase
                )
            );
            return user is not null ? Results.Ok(user) : Results.NotFound("User not found");
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Error retrieving users.");
        return Results.Problem("An error occurred while retrieving users.");
    }
});

// Create Users
app.MapPost("/users", (User newUser) =>
{
    try
    {
        lock (userLock)
        {
            // Validate username
            if (string.IsNullOrWhiteSpace(newUser.Username))
                return Results.Problem(
                    title: "Validation Error",
                    detail: "Username is required.",
                    statusCode: 400
                );

            // Username Length 
            if (newUser.Username.Length < 3 || newUser.Username.Length > 30)
                return Results.Problem(
                    title: "Validation Error",
                    detail: "Username must be between 3 and 30 characters.",
                    statusCode: 400
                );              

            // Validate age
            if (newUser.UserAge < 0 || newUser.UserAge > 120)
                return Results.Problem(
                    title: "Validation Error",
                    detail: "Age must be between 0 and 120.",
                    statusCode: 400
                ); 
                
            // Check for duplicate username
            var existingUser = users.FirstOrDefault(
                u => u.Username.Equals(
                    newUser.Username,
                    StringComparison.OrdinalIgnoreCase
                )
            );

            // Existing Username 
            if (existingUser is not null)
                return Results.Problem(
                    title: "Duplicate User",
                    detail: "Username already exists.",
                    statusCode: 409
                );

            users.Add(newUser);
            return Results.Created($"/users/{newUser.Username}", newUser);

        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Error retrieving users.");
        return Results.Problem("An error occurred while retrieving users.");
    }
});

// Update User
app.MapPut("/users/{username}", (string username, User updatedUser) =>
{
    try
    {
        lock (userLock)
        {
            var user = users.FirstOrDefault(
                u => u.Username.Equals(
                    username,
                    StringComparison.OrdinalIgnoreCase
                )
            );

            if (user is null) 
                return Results.Problem(
                    title: "User Not Found",
                    detail: "User not found.",
                    statusCode: 404
                );

            if (string.IsNullOrWhiteSpace(updatedUser.Username))
                return Results.BadRequest("Username is required.");

            if (updatedUser.UserAge < 0 || updatedUser.UserAge > 120)
                return Results.BadRequest("Invalid age.");

            // Prevent duplicate usernames
            var duplicate = users.FirstOrDefault(
                u => u.Username.Equals(
                    updatedUser.Username,
                    StringComparison.OrdinalIgnoreCase
                ) && u != user
            );

            if (duplicate is not null)
                return Results.Problem(
                    title: "Duplicate User",
                    detail: "Username already exists.",
                    statusCode: 409
                );

            user.Username = updatedUser.Username;
            user.UserAge = updatedUser.UserAge;

            return Results.Ok(user);
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Error retrieving users.");
        return Results.Problem("An error occurred while retrieving users.");
    }
});

// Delete User
app.MapDelete("/users/{username}", (string username) =>
{
    try
    {
        lock (userLock)
        {
            var user = users.FirstOrDefault(
                u => u.Username.Equals(
                    username,
                    StringComparison.OrdinalIgnoreCase
                )
            );
            if (user is null) 
                return Results.Problem(
                    title: "User Not Found",
                    detail: "User not found.",
                    statusCode: 404
                );

            users.Remove(user);
            return Results.Ok("User deleted successfully");
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Error retrieving users.");
        return Results.Problem("An error occurred while retrieving users.");
    }
});

app.Run();

//User Model
public class User
{
    public required string Username { get; set; }
    public int UserAge { get; set; }
}