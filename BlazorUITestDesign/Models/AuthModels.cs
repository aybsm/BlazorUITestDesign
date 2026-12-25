namespace BlazorUITestDesign.Models;

/// <summary>Body of POST /api/v1/auth/login.</summary>
public sealed record LoginRequest(string Email, string Password);

/// <summary>Answer of a successful login: the JWT to send as "Authorization: Bearer ..." and when it stops working.</summary>
public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, string Email);
