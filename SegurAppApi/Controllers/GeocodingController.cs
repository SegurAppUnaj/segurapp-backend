using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/geocoding")]
[AllowAnonymous]
public class GeocodingController : ControllerBase
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    private static readonly ConcurrentDictionary<string, (DateTime expiresAt, string json)> Cache = new();

    static GeocodingController()
    {
        HttpClient.DefaultRequestHeaders.Add("User-Agent", "SegurAppApi-UNAJ/1.0 (contacto: segurapp@unaj.edu.ar)");
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromQuery] string? query)
    {
        var rawQuery = !string.IsNullOrWhiteSpace(q) ? q : query;
        if (string.IsNullOrWhiteSpace(rawQuery) || rawQuery.Trim().Length < 2)
        {
            return Ok(Array.Empty<object>());
        }

        var cleanQuery = rawQuery.Trim();
        var cacheKey = $"search_{cleanQuery.ToLowerInvariant()}";

        if (Cache.TryGetValue(cacheKey, out var cached) && cached.expiresAt > DateTime.UtcNow)
        {
            return Content(cached.json, "application/json");
        }

        var results = await QueryPhotonSearchAsync(cleanQuery);

        if (results.Count == 0)
        {
            results = await QueryNominatimSearchAsync(cleanQuery);
        }

        if (results.Count == 0)
        {
            results = GetLocalFallbackMatches(cleanQuery);
        }

        var json = JsonSerializer.Serialize(results);
        Cache[cacheKey] = (DateTime.UtcNow.AddHours(12), json);

        return Content(json, "application/json");
    }

    [HttpGet("reverse")]
    public async Task<IActionResult> Reverse([FromQuery] double lat, [FromQuery] double lon)
    {
        var latStr = lat.ToString("F4", CultureInfo.InvariantCulture);
        var lonStr = lon.ToString("F4", CultureInfo.InvariantCulture);
        var cacheKey = $"rev_{latStr}_{lonStr}";

        if (Cache.TryGetValue(cacheKey, out var cached) && cached.expiresAt > DateTime.UtcNow)
        {
            return Content(cached.json, "application/json");
        }

        // 1. Obtener las 2 calles más cercanas / esquina mediante topología real de OSM
        var (cornerStreets, cityFromOsm) = await QueryCornerIntersectionAsync(lat, lon);

        // 2. Obtener datos complementarios de ciudad y calles mediante Photon Reverse
        var (photonStreets, photonCity) = await QueryPhotonReverseDetailsAsync(lat, lon);

        var city = !string.IsNullOrWhiteSpace(cityFromOsm) ? cityFromOsm : photonCity;

        string address;
        if (cornerStreets != null && cornerStreets.Count >= 2)
        {
            var intersection = $"{cornerStreets[0]} y {cornerStreets[1]}";
            address = !string.IsNullOrWhiteSpace(city) ? $"{intersection}, {city}" : intersection;
        }
        else if (photonStreets.Count >= 2)
        {
            var intersection = $"{photonStreets[0]} y {photonStreets[1]}";
            address = !string.IsNullOrWhiteSpace(city) ? $"{intersection}, {city}" : intersection;
        }
        else if (cornerStreets != null && cornerStreets.Count == 1)
        {
            var single = cornerStreets[0];
            address = !string.IsNullOrWhiteSpace(city) ? $"{single}, {city}" : single;
        }
        else if (photonStreets.Count == 1)
        {
            var single = photonStreets[0];
            address = !string.IsNullOrWhiteSpace(city) ? $"{single}, {city}" : single;
        }
        else
        {
            var nom = await QueryNominatimReverseAsync(lat, lon);
            address = !string.IsNullOrWhiteSpace(nom) ? nom : "Ubicación detectada en mapa";
        }

        var responseObj = new { address, latitude = lat, longitude = lon };
        var json = JsonSerializer.Serialize(responseObj);
        Cache[cacheKey] = (DateTime.UtcNow.AddHours(12), json);

        return Content(json, "application/json");
    }

    private static async Task<(List<string>? streets, string? city)> QueryCornerIntersectionAsync(double lat, double lon)
    {
        try
        {
            // Bounding box dinámico de ~165 metros alrededor de las coordenadas del usuario
            const double delta = 0.0015;
            double left = lon - delta;
            double right = lon + delta;
            double bottom = lat - delta;
            double top = lat + delta;

            var leftStr = left.ToString("F5", CultureInfo.InvariantCulture);
            var bottomStr = bottom.ToString("F5", CultureInfo.InvariantCulture);
            var rightStr = right.ToString("F5", CultureInfo.InvariantCulture);
            var topStr = top.ToString("F5", CultureInfo.InvariantCulture);

            var osmMapUrl = $"https://api.openstreetmap.org/api/0.6/map.json?bbox={leftStr},{bottomStr},{rightStr},{topStr}";

            using var req = new HttpRequestMessage(HttpMethod.Get, osmMapUrl);
            req.Headers.Add("User-Agent", "SegurAppApi-UNAJ/1.0 (contacto: segurapp@unaj.edu.ar)");
            var resp = await HttpClient.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return (null, null);

            var bytes = await resp.Content.ReadAsByteArrayAsync();
            var raw = Encoding.UTF8.GetString(bytes);
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("elements", out var elements)) return (null, null);

            var nodes = new Dictionary<long, (double lat, double lon)>();
            var elementsList = elements.EnumerateArray().ToList();

            foreach (var el in elementsList)
            {
                if (el.TryGetProperty("type", out var typeProp) && typeProp.GetString() == "node")
                {
                    long id = el.GetProperty("id").GetInt64();
                    double nLat = el.GetProperty("lat").GetDouble();
                    double nLon = el.GetProperty("lon").GetDouble();
                    nodes[id] = (nLat, nLon);
                }
            }

            var nodeStreets = new Dictionary<long, HashSet<string>>();
            var streetDistances = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

            var excludedHighways = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "footway", "steps", "pedestrian_crossing", "path", "cycleway", "bridleway", "track", "corridor"
            };

            foreach (var el in elementsList)
            {
                if (el.TryGetProperty("type", out var typeProp) && typeProp.GetString() == "way" &&
                    el.TryGetProperty("tags", out var tags))
                {
                    if (!tags.TryGetProperty("highway", out var hwProp) ||
                        !tags.TryGetProperty("name", out var nameProp))
                    {
                        continue;
                    }

                    var hw = hwProp.GetString();
                    var name = nameProp.GetString()?.Trim();
                    if (string.IsNullOrWhiteSpace(name) || (hw != null && excludedHighways.Contains(hw)))
                    {
                        continue;
                    }

                    // Filtrar nombres que no correspondan a vías transitables vehiculares/peatonales nombradas
                    if (name.StartsWith("Estacionamiento", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("Bicisenda", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!streetDistances.ContainsKey(name))
                    {
                        streetDistances[name] = double.MaxValue;
                    }

                    if (el.TryGetProperty("nodes", out var wayNodes))
                    {
                        foreach (var nIdProp in wayNodes.EnumerateArray())
                        {
                            long nId = nIdProp.GetInt64();
                            if (nodes.TryGetValue(nId, out var nCoords))
                            {
                                double dLat = (lat - nCoords.lat) * 111320;
                                double dLon = (lon - nCoords.lon) * 111320 * Math.Cos(lat * Math.PI / 180);
                                double dist = Math.Sqrt(dLat * dLat + dLon * dLon);

                                if (dist < streetDistances[name])
                                {
                                    streetDistances[name] = dist;
                                }

                                if (!nodeStreets.TryGetValue(nId, out var list))
                                {
                                    list = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                    nodeStreets[nId] = list;
                                }
                                list.Add(name);
                            }
                        }
                    }
                }
            }

            // 1. Priorizar nodo de intersección vial física (esquina real) con >= 2 calles distintas
            var intersections = new List<(double dist, string streetA, string streetB)>();
            foreach (var kvp in nodeStreets)
            {
                if (kvp.Value.Count >= 2 && nodes.TryGetValue(kvp.Key, out var nCoords))
                {
                    double dLat = (lat - nCoords.lat) * 111320;
                    double dLon = (lon - nCoords.lon) * 111320 * Math.Cos(lat * Math.PI / 180);
                    double dist = Math.Sqrt(dLat * dLat + dLon * dLon);

                    var stList = kvp.Value.ToList();
                    intersections.Add((dist, stList[0], stList[1]));
                }
            }

            if (intersections.Count > 0)
            {
                intersections.Sort((a, b) => a.dist.CompareTo(b.dist));
                return (new List<string> { intersections[0].streetA, intersections[0].streetB }, null);
            }

            // 2. Si no hay nodo dentro del radio, ordenar todas las calles detectadas por distancia
            if (streetDistances.Count >= 2)
            {
                var sorted = streetDistances.OrderBy(x => x.Value).Take(2).Select(x => x.Key).ToList();
                return (sorted, null);
            }

            if (streetDistances.Count == 1)
            {
                return (new List<string> { streetDistances.Keys.First() }, null);
            }

            return (null, null);
        }
        catch
        {
            return (null, null);
        }
    }

    private static async Task<(List<string> streets, string? city)> QueryPhotonReverseDetailsAsync(double lat, double lon)
    {
        var streets = new List<string>();
        string? city = null;

        try
        {
            var latStr = lat.ToString("F5", CultureInfo.InvariantCulture);
            var lonStr = lon.ToString("F5", CultureInfo.InvariantCulture);
            var url = $"https://photon.komoot.io/reverse?lat={latStr}&lon={lonStr}&limit=20";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return (streets, city);

            var bytes = await response.Content.ReadAsByteArrayAsync();
            var raw = Encoding.UTF8.GetString(bytes);
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("features", out var features)) return (streets, city);

            foreach (var feat in features.EnumerateArray())
            {
                if (!feat.TryGetProperty("properties", out var props)) continue;

                string? street = null;
                if (props.TryGetProperty("street", out var s) && !string.IsNullOrWhiteSpace(s.GetString()))
                {
                    street = s.GetString()!.Trim();
                }
                else if (props.TryGetProperty("osm_key", out var key) && key.GetString() == "highway" &&
                         props.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString()))
                {
                    street = n.GetString()!.Trim();
                }

                if (!string.IsNullOrWhiteSpace(street) &&
                    !street.StartsWith("Estacionamiento", StringComparison.OrdinalIgnoreCase) &&
                    !street.StartsWith("Bicisenda", StringComparison.OrdinalIgnoreCase))
                {
                    if (!streets.Any(existing => existing.Equals(street, StringComparison.OrdinalIgnoreCase) ||
                                                 existing.Contains(street, StringComparison.OrdinalIgnoreCase) ||
                                                 street.Contains(existing, StringComparison.OrdinalIgnoreCase)))
                    {
                        streets.Add(street);
                    }
                }

                if (city == null)
                {
                    if (props.TryGetProperty("city", out var ct) && !string.IsNullOrWhiteSpace(ct.GetString()))
                        city = ct.GetString()!.Trim();
                    else if (props.TryGetProperty("district", out var dist) && !string.IsNullOrWhiteSpace(dist.GetString()))
                        city = dist.GetString()!.Trim();
                    else if (props.TryGetProperty("locality", out var loc) && !string.IsNullOrWhiteSpace(loc.GetString()))
                        city = loc.GetString()!.Trim();
                    else if (props.TryGetProperty("county", out var cnty) && !string.IsNullOrWhiteSpace(cnty.GetString()))
                        city = cnty.GetString()!.Trim();
                }
            }
        }
        catch
        {
            // ignore
        }

        return (streets, city);
    }

    private static async Task<List<GeocodingResultDto>> QueryPhotonSearchAsync(string query)
    {
        var list = new List<GeocodingResultDto>();
        try
        {
            var url = $"https://photon.komoot.io/api/?q={Uri.EscapeDataString(query)}&lat=-34.794&lon=-58.211&limit=6";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return list;

            var raw = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("features", out var features)) return list;

            foreach (var feat in features.EnumerateArray())
            {
                var geom = feat.GetProperty("geometry");
                var coords = geom.GetProperty("coordinates");
                var lon = coords[0].GetDouble();
                var lat = coords[1].GetDouble();

                var props = feat.GetProperty("properties");
                var country = props.TryGetProperty("country", out var c) ? c.GetString() : "";
                var countryCode = props.TryGetProperty("countrycode", out var cc) ? cc.GetString() : "";

                var isArgentina = (country != null && country.Contains("Argentina", StringComparison.OrdinalIgnoreCase)) ||
                                  (countryCode != null && countryCode.Equals("AR", StringComparison.OrdinalIgnoreCase)) ||
                                  (lat < -21.0 && lat > -56.0 && lon < -53.0 && lon > -74.0);

                if (!isArgentina) continue;

                var name = props.TryGetProperty("name", out var n) ? n.GetString() : "";
                var street = props.TryGetProperty("street", out var s) ? s.GetString() : name;
                var houseNumber = props.TryGetProperty("housenumber", out var hn) ? hn.GetString() : "";
                var city = props.TryGetProperty("city", out var ct) ? ct.GetString() :
                           props.TryGetProperty("district", out var dist) ? dist.GetString() :
                           props.TryGetProperty("county", out var cnty) ? cnty.GetString() : "Gran Buenos Aires";
                var state = props.TryGetProperty("state", out var st) ? st.GetString() : "Buenos Aires";

                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(street)) parts.Add(street);
                if (!string.IsNullOrWhiteSpace(houseNumber)) parts.Add(houseNumber);
                if (!string.IsNullOrWhiteSpace(city)) parts.Add(city);
                if (!string.IsNullOrWhiteSpace(state)) parts.Add(state);

                list.Add(new GeocodingResultDto
                {
                    Id = $"photon_{lat.ToString("F5", CultureInfo.InvariantCulture)}_{lon.ToString("F5", CultureInfo.InvariantCulture)}",
                    DisplayName = string.Join(", ", parts),
                    Street = street ?? query,
                    StreetNumber = houseNumber ?? "",
                    City = city ?? "Buenos Aires",
                    State = state ?? "Buenos Aires",
                    Latitude = lat,
                    Longitude = lon
                });
            }
        }
        catch
        {
            // fallback silencioso
        }

        return list;
    }

    private static async Task<List<GeocodingResultDto>> QueryNominatimSearchAsync(string query)
    {
        var list = new List<GeocodingResultDto>();
        try
        {
            var contextual = query.Contains("Argentina", StringComparison.OrdinalIgnoreCase) ? query : $"{query}, Argentina";
            var url = $"https://nominatim.openstreetmap.org/search?format=json&q={Uri.EscapeDataString(contextual)}&countrycodes=ar&addressdetails=1&limit=5";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return list;

            var raw = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var lat = double.Parse(item.GetProperty("lat").GetString()!, CultureInfo.InvariantCulture);
                var lon = double.Parse(item.GetProperty("lon").GetString()!, CultureInfo.InvariantCulture);
                var displayName = item.GetProperty("display_name").GetString()!;

                var addr = item.TryGetProperty("address", out var a) ? a : default;
                var road = addr.ValueKind == JsonValueKind.Object && addr.TryGetProperty("road", out var r) ? r.GetString() : query;
                var house = addr.ValueKind == JsonValueKind.Object && addr.TryGetProperty("house_number", out var h) ? h.GetString() : "";
                var city = addr.ValueKind == JsonValueKind.Object && addr.TryGetProperty("city", out var c) ? c.GetString() : "Buenos Aires";
                var state = addr.ValueKind == JsonValueKind.Object && addr.TryGetProperty("state", out var st) ? st.GetString() : "Buenos Aires";

                list.Add(new GeocodingResultDto
                {
                    Id = $"osm_{lat.ToString("F5", CultureInfo.InvariantCulture)}_{lon.ToString("F5", CultureInfo.InvariantCulture)}",
                    DisplayName = displayName,
                    Street = road ?? query,
                    StreetNumber = house ?? "",
                    City = city ?? "Buenos Aires",
                    State = state ?? "Buenos Aires",
                    Latitude = lat,
                    Longitude = lon
                });
            }
        }
        catch
        {
            // ignore
        }

        return list;
    }

    private static async Task<string?> QueryNominatimReverseAsync(double lat, double lon)
    {
        try
        {
            var latStr = lat.ToString("F5", CultureInfo.InvariantCulture);
            var lonStr = lon.ToString("F5", CultureInfo.InvariantCulture);
            var url = $"https://nominatim.openstreetmap.org/reverse?format=json&lat={latStr}&lon={lonStr}&addressdetails=1";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;

            var raw = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(raw);

            if (doc.RootElement.TryGetProperty("address", out var addr))
            {
                var road = addr.TryGetProperty("road", out var r) ? r.GetString() :
                           doc.RootElement.TryGetProperty("name", out var n) ? n.GetString() : "";
                var house = addr.TryGetProperty("house_number", out var h) ? h.GetString() : "";
                var city = addr.TryGetProperty("town", out var t) ? t.GetString() :
                           addr.TryGetProperty("suburb", out var s) ? s.GetString() :
                           addr.TryGetProperty("city", out var c) ? c.GetString() : "";

                var parts = new List<string>();
                var streetWithNumber = string.Join(" ", new[] { road, house }.Where(x => !string.IsNullOrWhiteSpace(x))).Trim();
                if (!string.IsNullOrWhiteSpace(streetWithNumber)) parts.Add(streetWithNumber);
                if (!string.IsNullOrWhiteSpace(city)) parts.Add(city);

                if (parts.Count > 0) return string.Join(", ", parts);
            }
        }
        catch
        {
            // ignore
        }

        return null;
    }

    private static List<GeocodingResultDto> GetLocalFallbackMatches(string query)
    {
        var localCatalog = new (string name, string number, string city, string state, double lat, double lon)[]
        {
            ("Avenida Antártida Argentina", "1200", "Ranelagh", "Buenos Aires", -34.79430, -58.21155),
            ("Avenida Calchaquí", "6200", "Florencio Varela", "Buenos Aires", -34.78910, -58.27890),
            ("Avenida San Martín", "1500", "Florencio Varela", "Buenos Aires", -34.80210, -58.27540),
            ("Calle 14", "4500", "Berazategui", "Buenos Aires", -34.76340, -58.21340),
            ("Avenida Mitre", "1200", "Quilmes", "Buenos Aires", -34.72120, -58.25670),
            ("Avenida 12 de Octubre", "800", "Quilmes", "Buenos Aires", -34.72980, -58.26120),
            ("Avenida Dardo Rocha", "500", "Bernal", "Buenos Aires", -34.70890, -58.28120),
            ("Avenida Eva Perón", "3500", "Florencio Varela", "Buenos Aires", -34.81560, -58.26900),
            ("Avenida Hudson", "2200", "Hudson", "Buenos Aires", -34.82560, -58.17230)
        };

        var qLower = query.ToLowerInvariant();
        return localCatalog
            .Where(item => item.name.ToLowerInvariant().Contains(qLower) ||
                           item.city.ToLowerInvariant().Contains(qLower) ||
                           qLower.Contains(item.name.ToLowerInvariant().Split(' ').Last()))
            .Select(item => new GeocodingResultDto
            {
                Id = $"local_{item.lat:F4}_{item.lon:F4}",
                DisplayName = $"{item.name} {item.number}, {item.city}, {item.state}",
                Street = item.name,
                StreetNumber = item.number,
                City = item.city,
                State = item.state,
                Latitude = item.lat,
                Longitude = item.lon
            })
            .ToList();
    }
}

public class GeocodingResultDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("street")]
    public string Street { get; set; } = "";

    [JsonPropertyName("streetNumber")]
    public string StreetNumber { get; set; } = "";

    [JsonPropertyName("city")]
    public string City { get; set; } = "";

    [JsonPropertyName("state")]
    public string State { get; set; } = "";

    [JsonPropertyName("latitude")]
    public double Latitude { get; set; }

    [JsonPropertyName("longitude")]
    public double Longitude { get; set; }
}
