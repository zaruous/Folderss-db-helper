using Folderss.Plugins;
using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace MyPlugin
{
    /// <summary>
    /// Folderss 본체 환경(버전·테마·글꼴·그 밖의 본체 설정)을 읽는 창구. 플러그인 코드는 계약(GetAppSettings·IHostSettingsEvents)을
    /// 직접 부르지 말고 이것을 쓴다 — 구버전 본체(계약 1.0)·개발 호스트·테스트 가짜 호스트 대비와 기본값이 여기 한 곳에 있다.
    /// <list type="bullet">
    /// <item><see cref="Initialize"/>는 <c>MyPlugin.Initialize</c> 첫 줄에서 한 번 부른다. 그 전에는 기본값만 가진다.</item>
    /// <item>WPF 화면의 글꼴·크기는 이 값을 복사하지 말고 리소스(<see cref="Theme.AppFont"/>, <see cref="Theme.AppBaseFontSize"/>)에 연결한다
    /// (<see cref="Theme.ApplyWindow"/>). 이 값은 WPF 밖(HTML·CSS, 엑셀, 외부 프로그램)이나 코드로 크기를 계산할 때 쓴다.</item>
    /// <item>본체 설정이 바뀌면 <see cref="Changed"/>(UI 스레드). 화면은 <see cref="WatchWhileLoaded"/>로 붙어 있는 동안만 구독한다.</item>
    /// </list>
    /// </summary>
    internal sealed class HostEnvironment
    {
        private static HostEnvironment _current = new HostEnvironment(null);

        private readonly IPluginManager _manager;
        private HostEnvironmentValues _values = HostEnvironmentValues.Empty;

        private HostEnvironment(IPluginManager manager)
        {
            _manager = manager;
            Refresh();
        }

        public static HostEnvironment Current => _current;

        /// <summary>본체가 준 관리자로 초기화하고 설정 변경 알림을 구독한다(계약 1.1 본체만). 여러 번 불러도 처음 것만 쓴다.</summary>
        public static void Initialize(IPluginManager manager)
        {
            if (manager == null || _current._manager != null)
                return;
            _current = new HostEnvironment(manager);
            _current.CanNotifyChanges = TrySubscribeHost(_current);
        }

        /// <summary>파싱한 값(버전·키 조회). 테스트할 수 있는 순수 로직은 <see cref="HostEnvironmentValues"/>.</summary>
        public HostEnvironmentValues Values => _values;

        // ── 버전 ──
        public Version HostVersion => _values.HostVersion;
        public Version ContractVersion => _values.ContractVersion;
        public bool Supports(string key) => _values.Supports(key);

        /// <summary>본체가 설정 변경 알림(IHostSettingsEvents)을 주는지. false면 <see cref="Changed"/>는 오지 않는다.</summary>
        public bool CanNotifyChanges { get; private set; }

        // ── 테마 ──
        public string ThemeName => _values.ThemeName;

        /// <summary>어두운 테마인지. 본체가 알려 주지 않으면 PanelBackground 색 밝기로 판단한다(본체와 같은 계산).</summary>
        public bool IsDarkTheme => _values.IsDarkTheme ?? !IsLightPanelBackground();

        // ── 글꼴 ──

        /// <summary>지금 적용된 글꼴(WPF 개체). 내려받는 글꼴(Folderss Sans)처럼 Windows에 설치되지 않은 글꼴도 본체 리소스에서 가져온다.</summary>
        public FontFamily FontFamily =>
            Application.Current?.TryFindResource(Theme.AppFont) as FontFamily
            ?? new FontFamily(FontFamilyName);

        /// <summary>지금 적용된 글꼴 이름(WPF 밖에 넘길 때). 쉼표로 이은 대체 목록일 수 있다.</summary>
        public string FontFamilyName =>
            _values.FontFamilyName
            ?? (Application.Current?.TryFindResource(Theme.AppFont) as FontFamily)?.Source
            ?? "Segoe UI";

        public bool IsCustomFontFamily => _values.IsCustomFontFamily;

        /// <summary>지금 적용된 기본 글자 크기(사용자 값, 없으면 13).</summary>
        public double FontSize => Application.Current?.TryFindResource(Theme.AppBaseFontSize) is double size ? size : _values.FontSize;

        public bool IsCustomFontSize => _values.IsCustomFontSize;

        /// <summary>13 기준으로 디자인한 크기를 지금 기본 크기에 맞춰 바꾼다. 고정할 글자(아이콘)에는 쓰지 않는다.</summary>
        public double Scale(double designSize) => Math.Round(designSize * FontSize / HostEnvironmentValues.DefaultFontSize, 1);

        // ── 그 밖의 키(나중에 추가되는 본체 환경) ──
        public string Get(string key, string fallback = null) => _values.Get(key, fallback);
        public bool GetBool(string key, bool fallback) => _values.GetBool(key, fallback);
        public int GetInt(string key, int fallback) => _values.GetInt(key, fallback);
        public double GetDouble(string key, double fallback) => _values.GetDouble(key, fallback);

        /// <summary>본체 설정이 바뀐 뒤(테마 변경·설정 창 저장). 값은 이미 새로 읽혀 있다. 계약 1.0 본체면 오지 않는다.</summary>
        public event EventHandler Changed;

        /// <summary>본체 설정을 다시 읽는다. 알림이 없는 본체에서 직접 새로 고칠 때도 쓴다.</summary>
        public void Refresh()
        {
            if (_manager == null)
                return;
            try
            {
                _values = HostEnvironmentValues.Parse(_manager.GetAppSettings());
            }
            catch (Exception)
            {
                // 본체가 값을 주지 못하면 지난 값을 그대로 둔다(화면이 기본값으로 계속 동작).
            }
        }

        /// <summary>
        /// <paramref name="owner"/>가 화면에 붙어 있는 동안만 <see cref="Changed"/>에 <paramref name="refresh"/>를 건다.
        /// 이 창구는 플러그인이 끝날 때까지 남으므로, 해제하지 않으면 닫은 화면이 메모리에 남는다.
        /// </summary>
        public void WatchWhileLoaded(FrameworkElement owner, Action refresh)
        {
            if (owner == null || refresh == null)
                return;
            EventHandler handler = (s, e) => refresh();
            owner.Loaded += (s, e) =>
            {
                Changed -= handler;   // Loaded가 여러 번 와도 한 번만
                Changed += handler;
            };
            owner.Unloaded += (s, e) => Changed -= handler;
        }

        private void OnHostSettingsChanged(object sender, EventArgs e)
        {
            Refresh();
            var handler = Changed;
            if (handler == null)
                return;
            // 한 화면의 예외가 다른 화면 갱신을 막지 않게 하나씩 부른다(본체도 처리기 예외는 기록만 하고 넘어간다).
            foreach (EventHandler single in handler.GetInvocationList())
            {
                try
                {
                    single(this, EventArgs.Empty);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>계약 1.0 본체에는 IHostSettingsEvents 형식이 없어 그 형식을 쓰는 메서드를 JIT할 때 TypeLoadException이 난다 — 여기서 잡는다.</summary>
        private static bool TrySubscribeHost(HostEnvironment environment)
        {
            try
            {
                return SubscribeHost(environment);
            }
            catch (TypeLoadException)
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SubscribeHost(HostEnvironment environment)
        {
            if (!(environment._manager is IHostSettingsEvents events))
                return false;   // 개발 호스트·테스트 가짜 호스트
            events.AppSettingsChanged += environment.OnHostSettingsChanged;
            return true;
        }

        private static bool IsLightPanelBackground()
        {
            var color = Application.Current?.TryFindResource("PanelBackgroundColor") as Color?
                        ?? (Application.Current?.TryFindResource(Theme.PanelBackground) as SolidColorBrush)?.Color;
            if (color == null)
                return false;
            var c = color.Value;
            return 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B > 128;
        }
    }
}
