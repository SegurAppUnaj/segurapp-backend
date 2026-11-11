namespace SegurAppApi.Helpers;

public static class NotificationUrlHelper
{
    public static string BuildMapUrl(double lat, double lng) =>
        $"https://www.google.com/maps/search/?api=1&query={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    public static string? BuildWhatsAppUrl(string phone, string message)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (string.IsNullOrEmpty(digits))
            return null;

        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(message)}";
    }
}
