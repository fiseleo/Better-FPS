using System;
using System.IO;
using BetterFPS.Infrastructure;
using BetterFPS.Patches;
using BetterFPS.Presentation;
using BetterFPS.Systems;
using Colossal.IO.AssetDatabase;
using Game;
using Game.Modding;
using Game.Rendering;
using Game.SceneFlow;
using Game.Settings;
using Unity.Entities;

namespace BetterFPS
{
    public sealed class Mod : IMod
    {
        public static string DisplayVersion { get; private set; } = "1.0.2";
        public static string CurrentLocale { get; private set; } = "zh-HANT";

        public static void SetCurrentLocale(string locale)
        {
            CurrentLocale = LocalizationCatalog.NormalizeLocale(locale);
        }

        private BetterFpsSettings _settings;
        private BetterFpsLocaleSource _localeSource;
        private string[] _registeredLocales;

        private BetterFpsRenderControllerSystem _renderSystem;
        private BetterFpsGovernorSystem _governorSystem;
        private BetterFpsUiBridgeSystem _uiSystem;

        public void OnLoad(UpdateSystem updateSystem)
        {
            ModDiagnostics.Info("Better FPS v" + DisplayVersion + " OnLoad start.");

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
            {
                string modRoot = Path.GetDirectoryName(asset.path);
                if (!string.IsNullOrWhiteSpace(modRoot))
                {
                    LocalizationCatalog.SetModRoot(modRoot);
                }
                ModDiagnostics.Info("Asset path: " + asset.path);
            }

            _settings = new BetterFpsSettings(this);
            AssetDatabase.global.LoadSettings("BetterFPS", _settings, new BetterFpsSettings(this));
            _settings.CurrentLocale = LocalizationCatalog.NormalizeLocale(_settings.CurrentLocale);
            SetCurrentLocale(_settings.CurrentLocale);

            RefreshLocalizationSource();
            _settings.RegisterInOptionsUI();
            _settings.onSettingsApplied += OnSettingsApplied;

            // Initialize native CPU AVX2 + FMA3 engine before installing Harmony patches
            NativeAvx2Bridge.Initialize();

            // Install Harmony patches (UpdateSystem profiler transpiler + root-cause fixes + vanilla AVX2 kernels)
            EngineRootCausePatches.ApplyAll();

            // Register ECS systems
            updateSystem.UpdateAfter<BetterFpsRenderControllerSystem, CameraUpdateSystem>(SystemUpdatePhase.PreCulling);
            updateSystem.UpdateAt<BetterFpsGovernorSystem>(SystemUpdatePhase.MainLoop);
            updateSystem.UpdateAt<BetterFpsUiBridgeSystem>(SystemUpdatePhase.UIUpdate);

            var world = World.DefaultGameObjectInjectionWorld;
            _renderSystem = world?.GetOrCreateSystemManaged<BetterFpsRenderControllerSystem>();
            _governorSystem = world?.GetOrCreateSystemManaged<BetterFpsGovernorSystem>();
            _uiSystem = world?.GetOrCreateSystemManaged<BetterFpsUiBridgeSystem>();

            _renderSystem?.Initialize(_settings);
            _governorSystem?.Initialize(_settings);
            _uiSystem?.Initialize(_settings, _governorSystem, _renderSystem);

            BetterFpsSettings.OnApplyRecommendedDlssRequested = () => _governorSystem?.ApplyRecommendedDlssAndDisableVsync();
            BetterFpsSettings.OnApplyHq100FpsRequested = () => _governorSystem?.ApplyHighQuality100Fps();
            BetterFpsSettings.OnApply100FpsTurboRequested = () => _governorSystem?.Apply100FpsTurbo();
            BetterFpsSettings.OnExportProfilerReportRequested = () => _governorSystem?.ExportCurrentReport();
            BetterFpsSettings.OnResetProfilerRequested = () => _governorSystem?.ResetStats();

            ModDiagnostics.Info("Better FPS OnLoad complete.");
        }

        public void OnDispose()
        {
            BetterFpsSettings.OnApplyRecommendedDlssRequested = null;
            BetterFpsSettings.OnApplyHq100FpsRequested = null;
            BetterFpsSettings.OnApply100FpsTurboRequested = null;
            BetterFpsSettings.OnExportProfilerReportRequested = null;
            BetterFpsSettings.OnResetProfilerRequested = null;

            EngineRootCausePatches.RemoveAll();
            NativeAvx2Bridge.Shutdown();

            if (_settings != null)
            {
                _settings.onSettingsApplied -= OnSettingsApplied;
                _settings.UnregisterInOptionsUI();
            }

            UnregisterLocalizationSource();
            _localeSource = null;
            _settings = null;
            ModDiagnostics.Info("Better FPS disposed.");
        }

        private void OnSettingsApplied(Setting _)
        {
            if (_settings == null) return;
            _settings.CurrentLocale = LocalizationCatalog.NormalizeLocale(_settings.CurrentLocale);
            SetCurrentLocale(_settings.CurrentLocale);
            RefreshLocalizationSource();
            _renderSystem?.Initialize(_settings);
            _renderSystem?.MarkDirty();
            _governorSystem?.Initialize(_settings);
        }

        private void RefreshLocalizationSource()
        {
            UnregisterLocalizationSource();
            LocalizationCatalog.Invalidate();
            _localeSource = new BetterFpsLocaleSource(_settings);
            try
            {
                var mgr = GameManager.instance?.localizationManager;
                if (mgr == null) return;

                _registeredLocales = mgr.GetSupportedLocales() ?? new[] { "en-US" };
                for (int i = 0; i < _registeredLocales.Length; i++)
                {
                    mgr.AddSource(_registeredLocales[i], _localeSource);
                }
            }
            catch (Exception ex)
            {
                ModDiagnostics.Warn("Localization registration failed: " + ex.Message);
            }
        }

        private void UnregisterLocalizationSource()
        {
            if (_localeSource == null || _registeredLocales == null)
                return;

            try
            {
                var mgr = GameManager.instance?.localizationManager;
                if (mgr == null) return;
                for (int i = 0; i < _registeredLocales.Length; i++)
                {
                    mgr.RemoveSource(_registeredLocales[i], _localeSource);
                }
            }
            catch
            {
            }
            finally
            {
                _registeredLocales = null;
            }
        }
    }
}
