using System;
using System.Collections.Generic;
using System.Globalization;

namespace MyPlugin
{
    /// <summary>
    /// Folderss 본체 환경 값(<c>IPluginManager.GetAppSettings()</c> 사전)을 형식 있는 값으로 푼다. WPF 없음(순수 로직, 단위 테스트).
    /// 화면 쪽 창구는 <c>HostEnvironment</c>(Ui/HostEnvironment.cs).
    /// <para>
    /// 키는 Folderss 계약 버전이 오르며 늘어난다. 키가 없으면 본체가 그 기능을 모르는 것(구버전 본체·개발 호스트·테스트 가짜 호스트)이므로
    /// 기본값을 쓴다. 새 키가 필요하면 상수와 속성을 여기에 더하고, 없을 때의 기본값을 정한다.
    /// </para>
    /// </summary>
    internal sealed class HostEnvironmentValues
    {
        // ── 키(계약 1.0) ──
        public const string ThemeKey = "theme";

        // ── 키(계약 1.1) ──
        public const string HostVersionKey = "host.version";
        public const string ContractVersionKey = "host.contractVersion";
        public const string FontFamilyKey = "font.family";
        public const string FontFamilyIsCustomKey = "font.familyIsCustom";
        public const string FontSizeKey = "font.size";
        public const string FontSizeIsCustomKey = "font.sizeIsCustom";
        public const string ThemeIsDarkKey = "theme.isDark";

        /// <summary>본체 기본 글자 크기(Folderss Controls.xaml 기본 스타일과 같음). 구버전 본체면 이 값.</summary>
        public const double DefaultFontSize = 13;

        /// <summary>계약 1.0 본체는 버전 키를 주지 않는다.</summary>
        public static readonly Version Contract10 = new Version(1, 0, 0);

        public static readonly HostEnvironmentValues Empty = Parse(null);

        private readonly IReadOnlyDictionary<string, string> _values;

        private HostEnvironmentValues(IReadOnlyDictionary<string, string> values)
        {
            _values = values ?? new Dictionary<string, string>();
        }

        public static HostEnvironmentValues Parse(IReadOnlyDictionary<string, string> values)
        {
            return new HostEnvironmentValues(values);
        }

        // ── 버전 ──

        /// <summary>Folderss 버전. 모르면(계약 1.0 본체) null.</summary>
        public Version HostVersion => ParseVersion(Get(HostVersionKey));

        /// <summary>본체가 가진 계약 버전. 키가 없으면 1.0.0.</summary>
        public Version ContractVersion => ParseVersion(Get(ContractVersionKey)) ?? Contract10;

        /// <summary>본체 계약이 <paramref name="major"/>.<paramref name="minor"/> 이상인지.</summary>
        public bool ContractAtLeast(int major, int minor)
        {
            return ContractVersion >= new Version(major, minor, 0);
        }

        // ── 테마 ──

        public string ThemeName => Get(ThemeKey);

        /// <summary>어두운 테마인지. 본체가 알려 주지 않으면(계약 1.0) null — 화면 쪽이 테마 색 밝기로 판단한다.</summary>
        public bool? IsDarkTheme => GetBoolOrNull(ThemeIsDarkKey);

        // ── 글꼴 ──

        /// <summary>실제로 적용된 글꼴 이름. 모르면 null(화면 쪽이 AppFontFamily 리소스로 판단).</summary>
        public string FontFamilyName => Get(FontFamilyKey);

        public bool IsCustomFontFamily => GetBool(FontFamilyIsCustomKey, false);

        /// <summary>실제로 적용된 기본 글자 크기. 모르거나 이상한 값이면 13.</summary>
        public double FontSize
        {
            get
            {
                var size = GetDouble(FontSizeKey, DefaultFontSize);
                return size >= 6 && size <= 72 ? size : DefaultFontSize;
            }
        }

        public bool IsCustomFontSize => GetBool(FontSizeIsCustomKey, false);

        /// <summary>
        /// 13 기준으로 디자인한 크기를 지금 기본 크기에 맞춰 바꾼다(보조 글자 11.5 → 사용자 크기 15면 약 13.3).
        /// 고정해야 하는 글자(아이콘 등)에는 쓰지 않는다.
        /// </summary>
        public double Scale(double designSize)
        {
            return Math.Round(designSize * FontSize / DefaultFontSize, 1);
        }

        // ── 일반 키(나중에 추가되는 값) ──

        /// <summary>본체가 그 키를 주는지(새 기능이 있는 본체인지 확인할 때).</summary>
        public bool Supports(string key)
        {
            return key != null && _values.ContainsKey(key);
        }

        public string Get(string key, string fallback = null)
        {
            string value;
            return key != null && _values.TryGetValue(key, out value) && value != null ? value : fallback;
        }

        public bool GetBool(string key, bool fallback)
        {
            return GetBoolOrNull(key) ?? fallback;
        }

        public int GetInt(string key, int fallback)
        {
            int value;
            return int.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        /// <summary>숫자는 지역 설정과 무관하게 "." 소수점(본체가 그렇게 보낸다).</summary>
        public double GetDouble(string key, double fallback)
        {
            double value;
            return double.TryParse(Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                   && !double.IsNaN(value) && !double.IsInfinity(value)
                ? value
                : fallback;
        }

        private bool? GetBoolOrNull(string key)
        {
            var text = Get(key);
            if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
                return false;
            return null;
        }

        private static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            var plus = text.IndexOf('+');
            Version version;
            return Version.TryParse(plus >= 0 ? text.Substring(0, plus) : text, out version) ? version : null;
        }
    }
}
