// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Collections.Concurrent;
using System.Security.Cryptography;
using Agent.Lab;

namespace Agent.Server;

public enum Role
{
    Customer,
    Staff,
}

public sealed record SignedIn(Role Role, string Id);

/// <summary>
/// Demo sign-in without passwords: anyone may ask to be any invented person. What it shows is that the gate takes
/// the customer from here and never from the planner. Replace it before real use.
/// </summary>
public sealed class SignIns(Desk desk)
{
    private const int MostPeople = 10_000;

    private readonly ConcurrentDictionary<string, SignedIn> _people = new();

    public string? Start(string id)
    {
        if (_people.Count >= MostPeople) return null;
        if (id != DemoShop.Manager && desk.Customers.All(customer => customer.Id != id)) return null;
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _people[token] = new SignedIn(id == DemoShop.Manager ? Role.Staff : Role.Customer, id);
        return token;
    }

    public SignedIn? Find(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.Ordinal) ? _people.GetValueOrDefault(header[7..]) : null;
    }
}
