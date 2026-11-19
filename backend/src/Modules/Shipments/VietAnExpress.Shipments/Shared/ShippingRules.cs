
namespace VietAnExpress.Shipments.Shared;

/// <summary>
/// Quy tắc tính cân — PHẢI khớp frontend (web/src/features/create-order/constants.ts, RULES).
/// Đổi ở đây thì đổi cả frontend.
/// </summary>
internal static class ShippingRules
{
    /// <summary>Hệ số quy đổi thể tích: cân quy đổi (kg) = D × R × C (cm) / 5000.</summary>
    public const decimal VolumetricDivisor = 5000m;

    /// <summary>Chứng từ nặng hơn mức này tự chuyển thành hàng hoá (hãng không nhận DOC quá 2kg).</summary>
    public const decimal DocumentMaxWeightKg = 2m;

    public const int MaxPackageLines = 100;

    public static decimal Round(decimal kg) => decimal.Round(kg, 2, MidpointRounding.AwayFromZero);

    /// <summary>Cân tính cước = max(cân thực, cân quy đổi).</summary>
    public static decimal ChargeableWeight(decimal actualKg, decimal volumetricKg) => Math.Max(actualKg, volumetricKg);

    // Rules for ordinary customer packaging; the divisor is always 5,000.
    public static WeightRule Rule(string? carrier = null, string? hub = null)
    {
        var name = $"{carrier} {hub}".Trim().ToUpperInvariant();
        if (name == "UPS" || name.StartsWith("UPS ") || name.StartsWith("UPS|"))
            return new("half", name.Contains("EXPEDITED") ? 1m : 0.5m, 0);
        if (name == "DHL" || name.StartsWith("DHL ") || name.StartsWith("DHL|")) return new("half", 0.5m, 0.5m, 30m, 1m);
        // Ecommerce (12/11/2026): từng kiện dưới 1 kg làm tròn lên 0,05 kg (0,21 → 0,25; 0,66 → 0,7), từ 1 kg lên 0,1 kg (1,11 → 1,2); kích thước giữ số lẻ.
        if (name == "ECOMMERCE" || name.StartsWith("ECOMMERCE ") || name.StartsWith("ECOMMERCE|")) return new("none", EcomStepUnder1Kg, 0, EcomTiers: true);
        if (name == "FEDEX" || name.StartsWith("FEDEX ") || name.StartsWith("FEDEX|"))
            return new("half", 0.5m, 0.5m, name.Contains("FICP") ? 32.5m : 20.5m, 1m);
        // Mặc định (Chuyên tuyến, Aramex, SEA, chưa chọn hãng): từng kiện lấy cân lớn hơn, làm tròn lên 0,5 kg rồi nhân số kiện (CS chốt 09/11/2026).
        return new("half", 0.5m, 0.5m);
    }

    /// <summary>
    /// Cân quy đổi TỪNG KIỆN làm tròn LÊN bậc 0,5 kg rồi nhân số kiện (CS chốt 09/11/2026): 1,2 → 1,5 × 3 = 4,5.
    /// Ecommerce theo <see cref="EcomRoundUp"/>. Khớp frontend shared/lib/shipping-weight.ts.
    /// </summary>
    public const decimal VolumeStep = 0.5m;

    /// <summary>Ecommerce (12/11/2026, theo bảng giá theo gram): dưới 1 kg làm tròn lên bậc 0,05 kg, từ 1 kg trở lên bậc 0,1 kg.</summary>
    public const decimal EcomStepUnder1Kg = 0.05m;
    public const decimal EcomStepFrom1Kg = 0.1m;

    /// <summary>Ecommerce: 0,21 → 0,25; 0,66 → 0,7; 0,96 → 1; 1 giữ 1; 1,11 → 1,2; 1,56 → 1,6.</summary>
    public static decimal EcomRoundUp(decimal kg)
    {
        var under = RoundUp(kg, EcomStepUnder1Kg);
        return under < 1m ? under : RoundUp(kg, EcomStepFrom1Kg);
    }

    public static decimal LineVolume(int qty, decimal volumePerPiece, WeightRule rule) =>
        qty * (rule.EcomTiers ? EcomRoundUp(volumePerPiece)
            : RoundUp(volumePerPiece, rule.PieceStep is > 0 and < VolumeStep ? rule.PieceStep : rule.PieceStep > 0 ? VolumeStep : 0));

    /// <summary>Cân tính cước của dòng kiện = SL × cân 1 kiện (đã làm tròn theo hãng).</summary>
    public static decimal LineWeight(int qty, decimal actual, decimal volumePerPiece, WeightRule rule) =>
        qty * PieceWeight(actual, volumePerPiece, rule);

    /// <summary>Kích thước tính quy đổi: "half" làm tròn lên bậc 0,5 cm (CS chốt 09/11/2026: 30,2 → 30,5); Ecommerce giữ số lẻ.</summary>
    public static decimal Dimension(decimal cm, WeightRule rule) => rule.Dimension == "half" ? RoundUp(cm, 0.5m) : Math.Max(0, cm);

    public static decimal RoundUp(decimal kg, decimal step) => step > 0 ? decimal.Ceiling(Math.Max(0, kg) / step) * step : Math.Max(0, kg);

    public static decimal Volume(decimal length, decimal width, decimal height, WeightRule rule) =>
        Dimension(length, rule) * Dimension(width, rule) * Dimension(height, rule) / VolumetricDivisor;

    public static decimal PieceWeight(decimal actual, decimal volume, WeightRule rule) =>
        rule.EcomTiers ? EcomRoundUp(Math.Max(actual, volume)) : RoundUp(Math.Max(actual, volume), rule.PieceStep);

    public static decimal ShipmentWeight(decimal kg, WeightRule rule) =>
        Round(RoundUp(kg, rule.Threshold is { } threshold && kg > threshold ? rule.AboveStep : rule.ShipmentStep));
}

/// <param name="EcomTiers">Ecommerce: làm tròn từng kiện theo mức cân (<see cref="ShippingRules.EcomRoundUp"/>) thay cho <paramref name="PieceStep"/>.</param>
internal sealed record WeightRule(string Dimension, decimal PieceStep, decimal ShipmentStep, decimal? Threshold = null, decimal AboveStep = 0, bool EcomTiers = false);
