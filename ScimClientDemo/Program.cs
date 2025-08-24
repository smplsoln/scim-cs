using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public class Program
{

  private static readonly string BaseUrl = "http://localhost:3000/scim/v2";
 private static readonly string USERS_RESOURCE = "/Users";
  private static readonly string V = "/Users";
  private static readonly string USERS_URI = BaseUrl + USERS_RESOURCE;
  private static readonly string Token = Environment.GetEnvironmentVariable("SCIM_TOKEN") ?? "supersecret";

  private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = true
  };

  public static async Task Main()
  {
    using var http = new HttpClient();
    http.BaseAddress = new Uri(BaseUrl);
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

    // 1) Create user
    Console.WriteLine("➡ Creating user...");
    var newUser = new ScimUser
    {
      UserName = "john.doe@example.com",
      Name = new ScimName { GivenName = "John", FamilyName = "Doe" },
      Emails = new List<ScimEmail> { new ScimEmail { Value = "john.doe@example.com", Primary = true } },
      Active = true
    };
    var createdUser = await CreateUserAsync(http, newUser);
    Console.WriteLine("✅ Created user:");
    WriteJson(createdUser);

    // 2) List users
    Console.WriteLine("\n➡ Listing users...");
    var list = await ListUsersAsync(http);
    WriteJson(list);

    // 3) Get single user
    Console.WriteLine("\n➡ Getting user by id...");
    var got = await GetUserAsync(http, createdUser!.Id!);
    WriteJson(got);

    // 4) Patch user (partial update like Entra)
    Console.WriteLine("\n➡ Patching user (name.givenName -> \"Johnny\", active -> false)...");
    var patch = new PatchRequest
    {
      Operations = new List<PatchOperation>
            {
                new PatchOperation { Op = "replace", Path = "name.givenName", Value = "Johnny" },
                new PatchOperation { Op = "replace", Path = "active", Value = false }
            }
    };
    var patched = await PatchUserAsync(http, createdUser.Id!, patch);
    WriteJson(patched);

    // 5) Update user (full PUT)
    Console.WriteLine("\n➡ Updating user (full PUT) ...");
    var updated = new ScimUser
    {
      Id = createdUser.Id,
      UserName = "john.doe@example.com",
      Name = new ScimName { GivenName = "Jonathan", FamilyName = "Doe" },
      Emails = new List<ScimEmail> { new ScimEmail { Value = "john.doe@example.com", Primary = true } },
      Active = true
    };
    var putResult = await UpdateUserAsync(http, createdUser.Id!, updated);
    WriteJson(putResult);

    // 6) Delete user
    Console.WriteLine("\n➡ Deleting user ...");
    await DeleteUserAsync(http, createdUser.Id!);
    Console.WriteLine("✅ User deleted");
  }

  static async Task<ScimUser?> CreateUserAsync(HttpClient http, ScimUser user)
  {
    var json = JsonSerializer.Serialize(user, JsonOpts);
    using var content = new StringContent(json, Encoding.UTF8, "application/json");
    var res = await http.PostAsync(USERS_URI, content);
    res.EnsureSuccessStatusCode();
    var body = await res.Content.ReadAsStringAsync();
    return JsonSerializer.Deserialize<ScimUser>(body, JsonOpts);
  }

  static async Task<ListResponse<ScimUser>?> ListUsersAsync(HttpClient http)
  {
    var res = await http.GetAsync(USERS_URI);
    res.EnsureSuccessStatusCode();
    var body = await res.Content.ReadAsStringAsync();
    return JsonSerializer.Deserialize<ListResponse<ScimUser>>(body, JsonOpts);
  }

  static async Task<ScimUser?> GetUserAsync(HttpClient http, string id)
  {
    var res = await http.GetAsync(ToUsersIdUri(id));
    res.EnsureSuccessStatusCode();
    var body = await res.Content.ReadAsStringAsync();
    return JsonSerializer.Deserialize<ScimUser>(body, JsonOpts);
  }

  static async Task<ScimUser?> PatchUserAsync(HttpClient http, string id, PatchRequest patch)
  {
    var json = JsonSerializer.Serialize(patch, JsonOpts);
    var req = new HttpRequestMessage(new HttpMethod("PATCH"), ToUsersIdUri(id))
    {
      Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
    var res = await http.SendAsync(req);
    res.EnsureSuccessStatusCode();
    var body = await res.Content.ReadAsStringAsync();
    return JsonSerializer.Deserialize<ScimUser>(body, JsonOpts);
  }

  static async Task<ScimUser?> UpdateUserAsync(HttpClient http, string id, ScimUser user)
  {
    var json = JsonSerializer.Serialize(user, JsonOpts);
    using var content = new StringContent(json, Encoding.UTF8, "application/json");
    var res = await http.PutAsync(ToUsersIdUri(id), content);
    res.EnsureSuccessStatusCode();
    var body = await res.Content.ReadAsStringAsync();
    return JsonSerializer.Deserialize<ScimUser>(body, JsonOpts);
  }

  static async Task DeleteUserAsync(HttpClient http, string id)
  {
    var res = await http.DeleteAsync(ToUsersIdUri(id));
    res.EnsureSuccessStatusCode();
  }

  private static string ToUsersIdUri(string id)
  {
    return BaseUrl + $"/Users/{id}";
  }

  static void WriteJson(object? obj)
  {
    Console.WriteLine(JsonSerializer.Serialize(obj, JsonOpts));
  }
}

// ===== Models =====
public class ScimUser
{
  [JsonPropertyName("schemas")]
  public string[] Schemas { get; set; } = new[] { "urn:ietf:params:scim:schemas:core:2.0:User" };

  [JsonPropertyName("id")]
  public string? Id { get; set; }

  [JsonPropertyName("userName")]
  public string UserName { get; set; } = string.Empty;

  [JsonPropertyName("name")]
  public ScimName? Name { get; set; }

  [JsonPropertyName("emails")]
  public List<ScimEmail>? Emails { get; set; }

  [JsonPropertyName("active")]
  public bool? Active { get; set; }
}

public class ScimName
{
  [JsonPropertyName("givenName")]
  public string? GivenName { get; set; }

  [JsonPropertyName("familyName")]
  public string? FamilyName { get; set; }
}

public class ScimEmail
{
  [JsonPropertyName("value")]
  public string? Value { get; set; }

  [JsonPropertyName("type")]
  public string? Type { get; set; }

  [JsonPropertyName("primary")]
  public bool? Primary { get; set; }
}

public class ListResponse<T>
{
  [JsonPropertyName("Resources")]
  public List<T>? Resources { get; set; }

  [JsonPropertyName("totalResults")]
  public int TotalResults { get; set; }

  [JsonPropertyName("itemsPerPage")]
  public int ItemsPerPage { get; set; }

  [JsonPropertyName("startIndex")]
  public int StartIndex { get; set; }
}

public class PatchRequest
{
  [JsonPropertyName("schemas")]
  public string[] Schemas { get; set; } = new[] { "urn:ietf:params:scim:api:messages:2.0:PatchOp" };

  [JsonPropertyName("Operations")]
  public List<PatchOperation> Operations { get; set; } = new();
}

public class PatchOperation
{
  [JsonPropertyName("op")]
  public string? Op { get; set; }

  [JsonPropertyName("path")]
  public string? Path { get; set; }

  [JsonPropertyName("value")]
  public object? Value { get; set; }
}