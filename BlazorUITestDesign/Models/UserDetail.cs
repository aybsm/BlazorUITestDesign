using System.Text.Json.Serialization;

namespace BlazorUITestDesign.Models;

/// <summary>
/// A user from https://dummyjson.com/users, only harmless columns. The API also returns fake password,
/// SSN, bank card, IP and crypto fields: DummyJsonClient never requests them (it always uses select=).
/// </summary>
public class UserDetail
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("firstName")] public string FirstName { get; set; } = "";
    [JsonPropertyName("lastName")] public string LastName { get; set; } = "";
    [JsonPropertyName("age")] public int Age { get; set; }
    [JsonPropertyName("gender")] public string Gender { get; set; } = "";
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("image")] public string? Image { get; set; }
    [JsonPropertyName("role")] public string Role { get; set; } = "";
    [JsonPropertyName("birthDate")] public string? BirthDate { get; set; }
    [JsonPropertyName("address")] public UserAddress? Address { get; set; }
    [JsonPropertyName("company")] public UserCompany? Company { get; set; }

    [JsonIgnore] public string FullName => $"{FirstName} {LastName}";
}

public class UserAddress
{
    [JsonPropertyName("address")] public string Street { get; set; } = "";
    [JsonPropertyName("city")] public string City { get; set; } = "";
    [JsonPropertyName("state")] public string State { get; set; } = "";
    [JsonPropertyName("postalCode")] public string PostalCode { get; set; } = "";
    [JsonPropertyName("country")] public string Country { get; set; } = "";
}

public class UserCompany
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("department")] public string Department { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
}
