public static class EndingCreditText
{
    public static string Compose(string developer, string additional)
    {
        string extra = string.IsNullOrWhiteSpace(additional) ? "" : "\n\n" + additional.Trim();
        return Heading("Hephaestus Forge") +
            Heading("1인 개발 · 기획 · 프로그래밍 · 디자인") + developer +
            Heading("아트 · 사운드 제작 도구") + "Astra 6.3 Extra High" +
            Heading("오픈소스 라이브러리 · MIT") +
            "UniTask 2.5.11 · Cysharp, Inc.\nSupabase 8.19.0 · Supabase\n" +
            "System.Text.Json · .NET Foundation and Contributors\n" +
            "System.Reactive · Websocket.Client · BirdMessenger · MimeMapping" +
            Heading("애니메이션") + "DOTween · Demigiant\ndotween.demigiant.com/license.php" +
            Heading("사용 폰트 · SIL Open Font License 1.1") + "갈무리11\nCopyright (c) 2019–2025 Lee Minseo\n" +
            "Liberation Sans\nCopyright (c) 2010 Google Corporation\nCopyright (c) 2012 Red Hat, Inc." +
            Heading("게임 엔진") + "Unity 6000.3.22f1" +
            Heading("개발 지원") + "Claude · Codex" + extra +
            Heading("제작 연도") + "2026" +
            Heading("플레이해 주셔서 감사합니다.").TrimEnd();
    }

    private static string Heading(string text) => $"\n\n<color=#FFD575>{text}</color>\n";
}
