namespace LittleTips.Models;

/// <summary>三档字号对应的界面字号（DIP）。</summary>
public sealed record FontMetrics(double Title, double Scenario, double Header, double Row, double Status);

public static class AppearanceMetrics
{
    public static FontMetrics For(FontScale scale) => scale switch
    {
        FontScale.Small => new FontMetrics(Title: 13, Scenario: 12, Header: 11, Row: 12, Status: 11),
        FontScale.Large => new FontMetrics(Title: 16, Scenario: 15, Header: 14, Row: 15, Status: 14),
        _ => new FontMetrics(Title: 14, Scenario: 13, Header: 12, Row: 13, Status: 12)
    };
}
