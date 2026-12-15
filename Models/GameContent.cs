namespace LaunchDeck.Models;

public enum UpdateKind { Unknown, Ready, Required, Updating, Paused, LowSpace, NotInstalled }

public sealed record GameUpdate(UpdateKind Kind, string Detail, int? Percent = null)
{
    public static GameUpdate Unknown { get; } = new(UpdateKind.Unknown, "この起動元から更新状況を取得できません。");

    public string Label => Kind switch
    {
        UpdateKind.Ready => "すぐ遊べる",
        UpdateKind.Required => "更新あり",
        UpdateKind.Updating => Percent is { } progress ? $"更新中 {progress}%" : "更新中",
        UpdateKind.Paused => "一時停止",
        UpdateKind.LowSpace => "空き容量不足",
        UpdateKind.NotInstalled => "未インストール",
        _ => "状態不明"
    };
}

public sealed record Capture(string Path, DateTime CapturedAt, bool IsVideo);
