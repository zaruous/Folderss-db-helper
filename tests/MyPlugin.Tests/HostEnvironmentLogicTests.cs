using System;
using System.Collections.Generic;
using System.Globalization;
using MyPlugin;
using Xunit;

namespace MyPlugin.Tests
{
    /// <summary>
    /// 본체 환경 값(GetAppSettings 사전) 해석: 계약 1.1 본체의 키, 계약 1.0 본체·개발 호스트(키 없음)의 기본값,
    /// 이상한 값, 지역 설정과 무관한 숫자, 나중에 추가되는 키 조회.
    /// </summary>
    public class HostEnvironmentLogicTests
    {
        private static Dictionary<string, string> Contract11()
        {
            return new Dictionary<string, string>
            {
                ["theme"] = "Nord",
                ["host.version"] = "1.9.11.0",
                ["host.contractVersion"] = "1.1.0",
                ["font.family"] = "Folderss Sans",
                ["font.familyIsCustom"] = "true",
                ["font.size"] = "15",
                ["font.sizeIsCustom"] = "true",
                ["theme.isDark"] = "true",
            };
        }

        [Fact]
        public void Contract11Host_ReadsAllValues()
        {
            var values = HostEnvironmentValues.Parse(Contract11());

            Assert.Equal(new Version(1, 9, 11, 0), values.HostVersion);
            Assert.Equal(new Version(1, 1, 0), values.ContractVersion);
            Assert.True(values.ContractAtLeast(1, 1));
            Assert.False(values.ContractAtLeast(1, 2));
            Assert.Equal("Nord", values.ThemeName);
            Assert.True(values.IsDarkTheme);
            Assert.Equal("Folderss Sans", values.FontFamilyName);
            Assert.True(values.IsCustomFontFamily);
            Assert.Equal(15, values.FontSize);
            Assert.True(values.IsCustomFontSize);
        }

        [Fact]
        public void Contract10Host_UsesDefaults()
        {
            // 계약 1.0 본체: theme만 있고 버전·글꼴 키가 없다.
            var values = HostEnvironmentValues.Parse(new Dictionary<string, string> { ["theme"] = "Black" });

            Assert.Null(values.HostVersion);
            Assert.Equal(new Version(1, 0, 0), values.ContractVersion);
            Assert.False(values.ContractAtLeast(1, 1));
            Assert.Null(values.IsDarkTheme);          // 화면 쪽이 테마 색 밝기로 판단
            Assert.Null(values.FontFamilyName);       // 화면 쪽이 AppFontFamily 리소스로 판단
            Assert.False(values.IsCustomFontFamily);
            Assert.Equal(HostEnvironmentValues.DefaultFontSize, values.FontSize);
            Assert.False(values.IsCustomFontSize);
            Assert.False(values.Supports("font.size"));
        }

        [Fact]
        public void NoManager_Empty_UsesDefaults()
        {
            var values = HostEnvironmentValues.Empty;
            Assert.Null(values.ThemeName);
            Assert.Equal(13, values.FontSize);
            Assert.Equal(new Version(1, 0, 0), values.ContractVersion);
        }

        [Theory]
        [InlineData("abc")]
        [InlineData("")]
        [InlineData("NaN")]
        [InlineData("2")]      // 너무 작음
        [InlineData("500")]    // 너무 큼
        public void FontSize_InvalidValues_FallBackTo13(string text)
        {
            var dict = Contract11();
            dict["font.size"] = text;
            Assert.Equal(13, HostEnvironmentValues.Parse(dict).FontSize);
        }

        [Fact]
        public void Numbers_IgnoreCurrentCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                // 본체는 "." 소수점으로 보낸다. 소수점이 ","인 지역에서도 같게 읽어야 한다.
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var dict = Contract11();
                dict["font.size"] = "14.5";
                Assert.Equal(14.5, HostEnvironmentValues.Parse(dict).FontSize);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Fact]
        public void Scale_FollowsBaseSize()
        {
            var dict = Contract11();
            dict["font.size"] = "26";
            var values = HostEnvironmentValues.Parse(dict);
            Assert.Equal(23, values.Scale(11.5));     // 13 기준 11.5 → 26 기준 23
            Assert.Equal(11.5, HostEnvironmentValues.Empty.Scale(11.5));
        }

        [Fact]
        public void ContractVersion_IgnoresBuildMetadata()
        {
            var dict = Contract11();
            dict["host.contractVersion"] = "1.2.0+abc123";
            Assert.Equal(new Version(1, 2, 0), HostEnvironmentValues.Parse(dict).ContractVersion);
        }

        [Fact]
        public void FutureKeys_ReadThroughGenericAccessors()
        {
            // 나중에 본체가 키를 더해도 계약·템플릿을 바꾸지 않고 읽을 수 있어야 한다.
            var dict = Contract11();
            dict["editor.tabSize"] = "4";
            dict["editor.wordWrap"] = "TRUE";
            dict["editor.lineHeight"] = "1.25";
            var values = HostEnvironmentValues.Parse(dict);

            Assert.True(values.Supports("editor.tabSize"));
            Assert.Equal(4, values.GetInt("editor.tabSize", 2));
            Assert.True(values.GetBool("editor.wordWrap", false));
            Assert.Equal(1.25, values.GetDouble("editor.lineHeight", 1.0));
            Assert.Equal(2, values.GetInt("editor.missing", 2));
            Assert.Equal("기본", values.Get("editor.missing", "기본"));
            Assert.True(values.GetBool("theme", true));   // bool이 아닌 값("Nord")은 기본값
        }
    }
}
