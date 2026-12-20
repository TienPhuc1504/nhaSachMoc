using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace MVC_nhaSach.Services;

public sealed class VnPayLibrary
{
    private readonly SortedList<string, string> _requestData = new(new VnPayCompare());
    private readonly SortedList<string, string> _responseData = new(new VnPayCompare());

    public void AddRequestData(string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(value))
        {
            _requestData[key] = value;
        }
    }

    public void AddResponseData(string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(value))
        {
            _responseData[key] = value;
        }
    }

    public string GetResponseData(string key) =>
        _responseData.TryGetValue(key, out var value) ? value : string.Empty;

    public string CreateRequestUrl(string baseUrl, string hashSecret)
    {
        var queryBuilder = new StringBuilder();
        foreach (var (key, value) in _requestData)
        {
            if (!string.IsNullOrEmpty(value))
            {
                queryBuilder.Append(WebUtility.UrlEncode(key));
                queryBuilder.Append('=');
                queryBuilder.Append(WebUtility.UrlEncode(value));
                queryBuilder.Append('&');
            }
        }

        var queryString = queryBuilder.ToString();
        var signData = queryString.Length > 0 ? queryString[..^1] : string.Empty;
        var secureHash = ComputeHmacSha512(hashSecret, signData);

        return $"{baseUrl}?{queryString}vnp_SecureHash={secureHash}";
    }

    public bool ValidateSignature(string inputHash, string secretKey)
    {
        if (string.IsNullOrWhiteSpace(inputHash) || string.IsNullOrWhiteSpace(secretKey))
        {
            return false;
        }

        var rawData = BuildResponseHashData();
        var expectedHash = ComputeHmacSha512(secretKey, rawData);

        var expectedBytes = Encoding.UTF8.GetBytes(expectedHash.ToLowerInvariant());
        var actualBytes = Encoding.UTF8.GetBytes(inputHash.Trim().ToLowerInvariant());
        return expectedBytes.Length == actualBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    private string BuildResponseHashData()
    {
        var builder = new StringBuilder();
        foreach (var (key, value) in _responseData)
        {
            if (string.Equals(key, "vnp_SecureHashType", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "vnp_SecureHash", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrEmpty(value))
            {
                continue;
            }

            builder.Append(WebUtility.UrlEncode(key));
            builder.Append('=');
            builder.Append(WebUtility.UrlEncode(value));
            builder.Append('&');
        }

        return builder.Length > 0 ? builder.ToString(0, builder.Length - 1) : string.Empty;
    }

    public static string ComputeHmacSha512(string key, string inputData)
    {
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var inputBytes = Encoding.UTF8.GetBytes(inputData);
        using var hmac = new HMACSHA512(keyBytes);
        var hashBytes = hmac.ComputeHash(inputBytes);
        return Convert.ToHexStringLower(hashBytes);
    }

    public static string GetIpAddress(HttpContext context)
    {
        try
        {
            var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwarded))
            {
                var firstIp = forwarded.Split(',')[0].Trim();
                if (IPAddress.TryParse(firstIp, out var parsedForwarded))
                {
                    if (parsedForwarded.AddressFamily == AddressFamily.InterNetwork)
                    {
                        return parsedForwarded.ToString();
                    }
                    if (parsedForwarded.IsIPv4MappedToIPv6)
                    {
                        return parsedForwarded.MapToIPv4().ToString();
                    }
                }
            }

            var remoteIp = context.Connection.RemoteIpAddress;
            if (remoteIp is null || IPAddress.IsLoopback(remoteIp))
            {
                return "127.0.0.1";
            }

            if (remoteIp.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (remoteIp.IsIPv4MappedToIPv6)
                {
                    return remoteIp.MapToIPv4().ToString();
                }

                var ipv4 = Dns.GetHostEntry(remoteIp).AddressList
                    .FirstOrDefault(addr => addr.AddressFamily == AddressFamily.InterNetwork);
                return ipv4?.ToString() ?? "127.0.0.1";
            }

            return remoteIp.ToString();
        }
        catch
        {
            return "127.0.0.1";
        }
    }

    public static DateTime ToVietnamTime(DateTime utcTime)
    {
        var timeZoneId = OperatingSystem.IsWindows() ? "SE Asia Standard Time" : "Asia/Ho_Chi_Minh";
        var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcTime, DateTimeKind.Utc), tz);
    }

    public static string GetResponseMessage(string? responseCode) => responseCode switch
    {
        "00" => "Giao dịch VNPAY thành công.",
        "07" => "Trừ tiền thành công nhưng giao dịch bị nghi ngờ bất thường.",
        "09" => "Thẻ/tài khoản chưa đăng ký dịch vụ Internet Banking tại ngân hàng.",
        "10" => "Xác thực thông tin thẻ/tài khoản không đúng quá 3 lần.",
        "11" => "Đã hết hạn chờ thanh toán. Vui lòng thực hiện lại giao dịch.",
        "12" => "Thẻ/tài khoản của khách hàng bị khóa.",
        "13" => "Nhập sai mật khẩu xác thực giao dịch (OTP).",
        "24" => "Bạn đã hủy giao dịch thanh toán trên cổng VNPAY.",
        "51" => "Tài khoản không đủ số dư để thực hiện giao dịch.",
        "65" => "Tài khoản đã vượt quá hạn mức giao dịch trong ngày.",
        "75" => "Ngân hàng thanh toán đang bảo trì.",
        "79" => "Nhập sai mật khẩu thanh toán quá số lần quy định.",
        _ => string.IsNullOrWhiteSpace(responseCode)
            ? "Giao dịch VNPAY chưa hoàn tất."
            : $"Giao dịch VNPAY không thành công (mã lỗi: {responseCode})."
    };

    private sealed class VnPayCompare : IComparer<string>
    {
        private static readonly CompareInfo CompareInfo = CompareInfo.GetCompareInfo("en-US");

        public int Compare(string? x, string? y)
        {
            if (x == y) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            return CompareInfo.Compare(x, y, CompareOptions.Ordinal);
        }
    }
}
