module.exports = [
    '#if !UNITY_WEBGL && !UNITY_EDITOR',
    '#error WebGL player fixture only.',
    '#endif',
    'public static class SupabaseApi',
    '{',
    '    public const string Url = "http://127.0.0.1:18742";',
    '    public const string PublishableKey = "local-only";',
    '}', ''
].join('\n')
