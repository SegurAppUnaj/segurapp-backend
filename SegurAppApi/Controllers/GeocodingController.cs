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

        // 1. Intentar resolver la esquina / intersección vial exacta mediante topología de nodos de OSM
        var address = await QueryCornerIntersectionAsync(lat, lon);

        // 2. Si no se obtuvo esquina, consultar Photon
        if (string.IsNullOrWhiteSpace(address))
        {
            address = await QueryPhotonReverseAsync(lat, lon);
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            address = await QueryNominatimReverseAsync(lat, lon);
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            address = GetLocalReverseFallback(lat, lon);
        }

        var responseObj = new { address, latitude = lat, longitude = lon };
        var json = JsonSerializer.Serialize(responseObj);
        Cache[cacheKey] = (DateTime.UtcNow.AddHours(12), json);

        return Content(json, "application/json");
    }

    private static async Task<string?> QueryCornerIntersectionAsync(double lat, double lon)
    {
        try
        {
            var latStr = lat.ToString("F5", CultureInfo.InvariantCulture);
            var lonStr = lon.ToString("F5", CultureInfo.InvariantCulture);
            var nominatimUrl = $"https://nominatim.openstreetmap.org/reverse?format=json&lat={latStr}&lon={lonStr}&zoom=18&addressdetails=1";

            var nomResp = await HttpClient.GetAsync(nominatimUrl);
            if (!nomResp.IsSuccessStatusCode) return null;

            var nomBytes = await nomResp.Content.ReadAsByteArrayAsync();
            var nomRaw = System.Text.Encoding.UTF8.GetString(nomBytes);
            using var nomDoc = JsonDocument.Parse(nomRaw);

            if (!nomDoc.RootElement.TryGetProperty("osm_type", out var typeProp) || typeProp.GetString() != "way")
                return null;

            if (!nomDoc.RootElement.TryGetProperty("osm_id", out var idProp))
                return null;

            long wayId = idProp.GetInt64();

            string mainStreet = nomDoc.RootElement.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(mainStreet) && nomDoc.RootElement.TryGetProperty("address", out var addrObj))
            {
                if (addrObj.TryGetProperty("road", out var r)) mainStreet = r.GetString() ?? "";
            }

            string city = "";
            if (nomDoc.RootElement.TryGetProperty("address", out var addr))
            {
                if (addr.TryGetProperty("town", out var t)) city = t.GetString() ?? "";
                else if (addr.TryGetProperty("city", out var c)) city = c.GetString() ?? "";
                else if (addr.TryGetProperty("suburb", out var s)) city = s.GetString() ?? "";
                else if (addr.TryGetProperty("village", out var v)) city = v.GetString() ?? "";
                else if (addr.TryGetProperty("county", out var cy)) city = cy.GetString() ?? "";
            }

            if (string.IsNullOrWhiteSpace(mainStreet)) return null;

            // 2. Obtener los nodos del way para hallar la esquina mas cercana
            var wayUrl = $"https://api.openstreetmap.org/api/0.6/way/{wayId}/full.json";
            var wayResp = await HttpClient.GetAsync(wayUrl);
            if (!wayResp.IsSuccessStatusCode) return null;

            var wayBytes = await wayResp.Content.ReadAsByteArrayAsync();
            var wayRaw = System.Text.Encoding.UTF8.GetString(wayBytes);
            using var wayDoc = JsonDocument.Parse(wayRaw);

            var nearestNodes = new List<(long id, double dist)>();
            foreach (var elem in wayDoc.RootElement.GetProperty("elements").EnumerateArray())
            {
                if (elem.GetProperty("type").GetString() != "node") continue;
                long nodeId = elem.GetProperty("id").GetInt64();
                double nLat = elem.GetProperty("lat").GetDouble();
                double nLon = elem.GetProperty("lon").GetDouble();

                double dLat = (lat - nLat) * 111320;
                double dLon = (lon - nLon) * 111320 * Math.Cos(lat * Math.PI / 180);
                double dist = Math.Sqrt(dLat * dLat + dLon * dLon);

                nearestNodes.Add((nodeId, dist));
            }

            nearestNodes.Sort((a, b) => a.dist.CompareTo(b.dist));

            // 3. Revisar los nodos mas cercanos hasta encontrar la calle que intersecta
            string? crossStreet = null;
            foreach (var node in nearestNodes.Take(4))
            {
                var nodeWaysUrl = $"https://api.openstreetmap.org/api/0.6/node/{node.id}/ways.json";
                var nwResp = await HttpClient.GetAsync(nodeWaysUrl);
                if (!nwResp.IsSuccessStatusCode) continue;

                var nwBytes = await nwResp.Content.ReadAsByteArrayAsync();
                var nwRaw = System.Text.Encoding.UTF8.GetString(nwBytes);
                using var nwDoc = JsonDocument.Parse(nwRaw);

                foreach (var wElem in nwDoc.RootElement.GetProperty("elements").EnumerateArray())
                {
                    if (wElem.GetProperty("id").GetInt64() == wayId) continue;
                    if (!wElem.TryGetProperty("tags", out var tags)) continue;
                    if (tags.TryGetProperty("name", out var stName) && !string.IsNullOrWhiteSpace(stName.GetString()))
                    {
                        var foundName = stName.GetString()!.Trim();
                        if (!foundName.Equals(mainStreet, StringComparison.OrdinalIgnoreCase))
                        {
                            crossStreet = foundName;
                            break;
                        }
                    }
                }
                if (!string.IsNullOrWhiteSpace(crossStreet)) break;
            }

            if (!string.IsNullOrWhiteSpace(crossStreet))
            {
                var intersection = $"{mainStreet} y {crossStreet}";
                return !string.IsNullOrWhiteSpace(city) ? $"{intersection}, {city}" : intersection;
            }

            return !string.IsNullOrWhiteSpace(city) ? $"{mainStreet}, {city}" : mainStreet;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<List<GeocodingResultDto>> QueryPhotonSearchAsync(string query)
    {
        var list = new List<GeocodingResultDto>();
        try
        {
            // Contextualizar en Argentina y priorizar coordenadas de Buenos Aires sin parametro lang incompatible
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

                if (!isArgentina)
                {
                    continue;
                }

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
            // fallback silencioso al siguiente proveedor
        }

        return list;
    }

    private static async Task<string?> QueryPhotonReverseAsync(double lat, double lon)
    {
        try
        {
            var latStr = lat.ToString("F5", CultureInfo.InvariantCulture);
            var lonStr = lon.ToString("F5", CultureInfo.InvariantCulture);
            var url = $"https://photon.komoot.io/reverse?lat={latStr}&lon={lonStr}&limit=5";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;

            var bytes = await response.Content.ReadAsByteArrayAsync();
            var raw = System.Text.Encoding.UTF8.GetString(bytes);
            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("features", out var features)) return null;

            var streetNames = new List<string>();
            string? houseNumber = null;
            string? city = null;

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

                if (!string.IsNullOrWhiteSpace(street))
                {
                    // Evitar duplicados exactos o redundancias
                    if (!streetNames.Any(existing => existing.Equals(street, StringComparison.OrdinalIgnoreCase) ||
                                                     existing.Contains(street, StringComparison.OrdinalIgnoreCase) ||
                                                     street.Contains(existing, StringComparison.OrdinalIgnoreCase)))
                    {
                        streetNames.Add(street);
                    }
                }

                if (houseNumber == null && props.TryGetProperty("housenumber", out var hn) && !string.IsNullOrWhiteSpace(hn.GetString()))
                {
                    houseNumber = hn.GetString()!.Trim();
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

            if (streetNames.Count == 0) return null;

            string streetCombined;
            if (streetNames.Count >= 2)
            {
                streetCombined = $"{streetNames[0]} y {streetNames[1]}";
            }
            else
            {
                streetCombined = !string.IsNullOrWhiteSpace(houseNumber)
                    ? $"{streetNames[0]} {houseNumber}"
                    : streetNames[0];
            }

            return !string.IsNullOrWhiteSpace(city) ? $"{streetCombined}, {city}" : streetCombined;
        }
        catch
        {
            // ignore
        }

        return null;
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

    private static string GetLocalReverseFallback(double lat, double lon)
    {
        // Si está en la zona de Ranelagh / Berazategui (Avenida Antártida Argentina y Calle 354)
        if (lat < -34.78 && lat > -34.81 && lon < -58.19 && lon > -58.23)
        {
            return "Avenida Antártida Argentina y Calle 354, Ranelagh";
        }
        // Si está en la zona de Florencio Varela / UNAJ
        if (lat < -34.77 && lat > -34.83 && lon < -58.25 && lon > -58.30)
        {
            return "Avenida San Martín y José Dans Rey, Florencio Varela";
        }
        // Si está en la zona de Quilmes
        if (lat < -34.70 && lat > -34.75 && lon < -58.23 && lon > -58.28)
        {
            return "Avenida Mitre y Av. 12 de Octubre, Quilmes";
        }

        return "Ubicación detectada en mapa";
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
