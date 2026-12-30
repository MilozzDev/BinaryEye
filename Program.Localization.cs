using System;
using System.Collections.Generic;
using System.Globalization;

public static partial class Program
{
    internal static class Loc
    {
        public static readonly string[] SupportedCodes = new string[]
        {
            "pl", "en", "es", "pt-BR", "ru", "zh-CN"
        };

        public static string CurrentCode { get; private set; }

        private static readonly Dictionary<string, Dictionary<string, string>> _tables = BuildTables();

        static Loc()
        {
            CurrentCode = "en";
        }

        public static void ApplyLanguage(string settingCode)
        {
            if (string.IsNullOrEmpty(settingCode) || string.Equals(settingCode, "auto", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
                    if (two == "pl") CurrentCode = "pl";
                    else if (two == "es") CurrentCode = "es";
                    else if (two == "pt") CurrentCode = "pt-BR";
                    else if (two == "ru") CurrentCode = "ru";
                    else if (two == "zh") CurrentCode = "zh-CN";
                    else CurrentCode = "en";
                }
                catch
                {
                    CurrentCode = "en";
                }
                return;
            }

            for (int i = 0; i < SupportedCodes.Length; i++)
            {
                if (string.Equals(SupportedCodes[i], settingCode, StringComparison.OrdinalIgnoreCase))
                {
                    CurrentCode = SupportedCodes[i];
                    return;
                }
            }

            CurrentCode = "en";
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> dict;
            string val;

            if (_tables.TryGetValue(CurrentCode, out dict) && dict.TryGetValue(key, out val))
                return val;
            if (_tables.TryGetValue("en", out dict) && dict.TryGetValue(key, out val))
                return val;
            if (_tables.TryGetValue("pl", out dict) && dict.TryGetValue(key, out val))
                return val;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key);
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }

        private static Dictionary<string, Dictionary<string, string>> BuildTables()
        {
            Dictionary<string, Dictionary<string, string>> all = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

            all["pl"] = BuildPl();
            all["en"] = BuildEn();
            all["es"] = BuildEs();
            all["pt-BR"] = BuildPtBr();
            all["ru"] = BuildRu();
            all["zh-CN"] = BuildZhCn();

            return all;
        }

        private static Dictionary<string, string> BuildPl()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["nav_studio"] = "Studio";
            d["nav_colors"] = "Kolory i Oko";
            d["nav_iris"] = "Iris Scanner";
            d["nav_taskbar"] = "Pasek Win11";
            d["nav_perf"] = "Wydajność";

            d["zone_pupil"] = "Źrenica";
            d["zone_iris"] = "Tęczówka";
            d["zone_sclera"] = "Spojówka";
            d["zone_eyelid"] = "Powieki";

            d["lash_0"] = "Realistyczne (kępki)";
            d["lash_1"] = "Delikatne (naturalne)";
            d["lash_2"] = "Gęste / Manga (wyraziste)";
            d["lash_3"] = "Kocie oko (Winged)";
            d["lash_4"] = "Cyber / Świecące (Neon)";

            d["tb_state_0"] = "Pulpit (Desktop)";
            d["tb_state_1"] = "Otwarte okno (Visible Window)";
            d["tb_state_2"] = "Zmaksymalizowane okno (Maximized)";
            d["tb_state_3"] = "Menu Start otwarte";
            d["tb_state_4"] = "Wyszukiwanie otwarte";
            d["tb_state_5"] = "Oszczędzanie baterii";

            d["tb_style_0"] = "Przezroczysty (Clear - 100% jasne ikony)";
            d["tb_style_1"] = "Rozmycie (Blur)";
            d["tb_style_2"] = "Szkło Fluent (Acrylic)";
            d["tb_style_3"] = "Jednolity kolor (Tint / Solid)";
            d["tb_style_4"] = "Akcent koloru źrenicy (Eye Sync Acrylic)";
            d["tb_style_5"] = "Domyślny Windows 11 (Normal)";

            d["tip_ac_safe"] = "100% Anti-Cheat Safe: zero GetAsyncKeyState, zero OpenProcess na grach, 0% CPU w trybie pełnoekranowym.";
            d["tip_close_studio"] = "Zamknij okno Studio (tapeta działa dalej w tle)";
            d["btn_reset_eye"] = "↺  Reset oka";
            d["btn_exit_wallpaper"] = "⏻  Wyłącz tapetę";
            d["badge_game_pause"] = "PAUZA W GRZE";
            d["badge_idle"] = "IDLE";

            d["studio_quick_styles"] = "Szybkie style (1 klik)";
            d["style_0_name"] = "Klasyk";
            d["style_1_name"] = "Fotoreal";
            d["style_2_name"] = "Cyber";
            d["style_3_name"] = "Kocie";
            d["style_4_name"] = "Noc OLED";
            d["style_0_sub"] = "Czerwień 0/1";
            d["style_1_sub"] = "Maksymalny detal";
            d["style_2_sub"] = "Neonowy cyjan";
            d["style_3_sub"] = "Pionowa źrenica";
            d["style_4_sub"] = "Ciemne 45%";
            d["studio_live_preview"] = "Podgląd oka na żywo";
            d["studio_live_preview_sub"] = "Źrenica podąża za kursorem w oknie Studio.";
            d["studio_brightness"] = "Jasność OLED (30–100%)";
            d["studio_density"] = "Gęstość siatki";
            d["density_0"] = "Normalna";
            d["density_1"] = "Wysoka";
            d["density_2"] = "Ultra-HD";
            d["studio_lashes"] = "Rzęsy";
            d["studio_custom_scan"] = "Własny skan tęczówki";
            d["studio_popular_themes"] = "Popularne motywy";

            d["colors_map_title"] = "Interaktywna mapa stref oka";
            d["colors_map_hint"] = "Kliknij prosto w Źrenicę, Tęczówkę, Spojówkę albo Powiekę.";
            d["colors_btn_palette"] = "Paleta...";
            d["colors_btn_default"] = "Domyślny";
            d["colors_btn_save_theme"] = "Zapisz bieżący motyw";
            d["colors_btn_del_theme"] = "Usuń własny";
            d["colors_themes_title"] = "Motywy (16 wbudowanych + własne)";
            d["colors_custom_prefix"] = "Własny";
            d["colors_details_title"] = "Znaki i detale";
            d["colors_chars_lbl"] = "Znaki w oku";
            d["charset_0"] = "Binarny 0/1";
            d["charset_1"] = "HEX";
            d["charset_2"] = "ASCII";
            d["charset_3"] = "Własny tekst";
            d["colors_custom_chars_tip"] = "Np. ANIA lub ♡01";
            d["colors_catchlight_lbl"] = "Blik źrenicy";
            d["catchlight_0"] = "Kropka";
            d["catchlight_1"] = "Podwójne okno";
            d["catchlight_2"] = "Brak";
            d["colors_backdrop_lbl"] = "Podkład hybrydowy (0–45%)";
            d["colors_limbal_lbl"] = "Rąbek zewnętrzny (0–100%)";

            d["pill_custom_scan"] = "Własny skan";
            d["pill_truecolor"] = "TrueColor RGB";
            d["pill_dark_pupil"] = "Czarna źrenica";
            d["pill_cat_pupil"] = "Kocia źrenica";
            d["state_on"] = "WŁ.";
            d["state_off"] = "WYŁ.";

            d["iris_btn_load"] = "Wczytaj zdjęcie...";
            d["iris_btn_rotate"] = "Obróć 90°";
            d["iris_btn_auto"] = "Auto-wykryj";
            d["iris_btn_reset"] = "Reset";
            d["iris_btn_eraser"] = "Gumka blików";
            d["iris_tip_eraser"] = "Tryb malowania maski blików: LPM maluje czerwono, Shift+LPM cofa. Obrót 90° czyści maskę.";
            d["iris_btn_clear_mask"] = "Czyść maskę";
            d["iris_canvas_hint"] = "Przeciągnij krawędzie okręgów lub krzyżyk źrenicy • Rolka = zoom • PPM/SPM = przesuwanie • Upuść JPG/PNG";
            d["iris_tg_active"] = "Własny skan aktywny na tapecie";
            d["iris_status_need_photo"] = "Najpierw wczytaj zdjęcie oka i kliknij „Zastosuj na tapecie”.";
            d["iris_seg_live_eye"] = "Żywe oko 0/1";
            d["iris_seg_disc_360"] = "Tęczówka 360°";
            d["iris_tg_autoclean"] = "Usuwaj rzęsy i bliki (Auto 360°)";
            d["iris_tg_truecolor"] = "Prawdziwe kolory tęczówki (TrueColor)";
            d["iris_tg_cat"] = "Kocia źrenica (pionowa szczelina)";
            d["iris_tg_dark_pupil"] = "Czarna źrenica jak na zdjęciu";
            d["iris_tg_sync_pupil"] = "Dopasuj kolor źrenicy do tęczówki";
            d["iris_lbl_vivid"] = "Wyrazistość / Jasność tęczówki";
            d["iris_status_initial"] = "Wczytaj zdjęcie oka (JPG/PNG), aby rozpocząć skanowanie.";
            d["iris_btn_apply"] = "Zastosuj na tapecie";
            d["iris_hist_title"] = "Historia";
            d["iris_hist_sub"] = "Max 12 zdjęć";
            d["iris_btn_del_hist"] = "Usuń zaznaczone";
            d["iris_btn_clear_hist"] = "Wyczyść";
            d["iris_status_eraser_on"] = "Gumka aktywna: LPM maluje blik (czerwono), Shift+LPM cofa.";
            d["iris_ofd_title"] = "Wybierz zdjęcie oka do zeskanowania";
            d["iris_ofd_filter"] = "Obrazy oka|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Wszystkie pliki|*.*";
            d["iris_status_load_fail"] = "Nie udało się wczytać wybranego obrazu.";
            d["iris_status_loaded_hist"] = "Wczytano z historii z zapisanymi okręgami.";
            d["iris_status_load_err"] = "Błąd wczytywania zdjęcia: {0}";
            d["iris_status_reset"] = "Przywrócono domyślne położenie okręgów.";
            d["iris_status_auto_ok"] = "Auto-wykrycie zakończone — możesz jeszcze precyzyjnie poprawić okręgi.";
            d["iris_status_auto_unsure"] = "Auto-wykrycie niepewne — dopasuj okręgi ręcznie.";
            d["iris_status_no_scan"] = "Brak zeskanowanej tęczówki do zastosowania.";
            d["iris_status_applied"] = "Zastosowano skan na żywej tapecie! (custom_iris.bin zapisany)";
            d["iris_hist_empty"] = "Brak zapisanych zdjęć — wczytane oczy pojawią się tutaj.";
            d["iris_empty_t1"] = "Kliknij tutaj lub upuść zdjęcie oka (JPG / PNG)";
            d["iris_empty_t2"] = "Zbliżenie Twojego oka, bliskiej osoby albo kota";

            d["tb_btn_reconnect"] = "Odśwież połączenie";
            d["tb_tap_waiting"] = "XAML TAP oczekuje...";
            d["tb_tap_active"] = "XAML TAP aktywny (tło: {0} / linie: {1})";
            d["tb_tap_no_dll"] = "Brak BinaryEye.TaskbarTap.dll (tryb zapasowy)";
            d["tb_tap_hr"] = "TAP oczekuje (HR: 0x{0:X8})";
            d["tb_live_state_init"] = "Aktywny stan: —";
            d["tb_live_state"] = "Aktywny stan: {0} → {1}";
            d["tb_btn_oneclick"] = "1 klik: Pełna przezroczystość";
            d["tb_dock_title"] = "Animacja ikon paska zadań (macOS Hover)";
            d["tb_tg_macos_anim"] = "Animacja powiększania ikon (macOS Hover)";
            d["tb_desc_macos_anim"] = "Płynne unoszenie i powiększanie ikon po najechaniu kursorem.";
            d["tb_sec_main"] = "Główne ustawienia paska";
            d["tb_hide_all"] = "Ukryj cały pasek (z ikonami i zegarem)";
            d["tb_hide_all_desc"] = "Całkowicie ukrywa wszystkie ikony, przycisk Start i zegar na pulpicie.";
            d["tb_reveal_hover"] = "Pokaż pasek po najechaniu na dół ekranu";
            d["tb_tg_desktop_clear"] = "Przezroczysty pasek na pulpicie";
            d["tb_desc_desktop_clear"] = "Na czystym pulpicie usuwa tło paska zadań, odsłaniając całe oko pod ikonami.";
            d["tb_tg_hide_line"] = "Ukryj górną linię paska (BackgroundStroke)";
            d["tb_desc_hide_line"] = "Usuwa cienką poziomą krawędź nad paskiem zadań dla efektu bez ramki.";
            d["tb_tg_max_dim"] = "Przyciemnij / rozjaśnij przy zmaksymalizowanym oknie";
            d["tb_desc_max_dim"] = "Gdy okno zajmuje cały ekran, dodaje półprzezroczyste tło dla lepszej czytelności ikon.";
            d["tb_tg_eye_sync"] = "Dopasuj kolor paska do koloru oka (Eye Sync)";
            d["tb_desc_eye_sync"] = "Automatycznie barwi półprzezroczyste tło paska kolorem aktualnego motywu oka.";
            d["tb_tg_restore_start"] = "Przywróć pasek przy Menu Start i Wyszukiwaniu";
            d["tb_desc_restore_start"] = "Po otwarciu Menu Start lub Wyszukiwania przywraca czytelne tło paska zadań.";
            d["tb_sec_presets"] = "Szybkie presety (1 klik)";
            d["tb_preset_clean"] = "Czyste Oko";
            d["tb_preset_clear"] = "Pełna przezroczystość";
            d["tb_preset_sync"] = "Kolor oka";
            d["tb_preset_default"] = "Domyślny Windows 11";
            d["tb_sec_adv"] = "Zaawansowane (intensywność i kolor zabarwienia)";
            d["tb_adv_hint_off"] = "Włącz „Eye Sync” lub przyciemnianie okna, aby dostosować krycie i zabarwienie.";
            d["tb_adv_hint_sync"] = "Kolor pobierany jest automatycznie z oka. Użyj suwaka, aby zmienić krycie tła.";
            d["tb_adv_hint_max"] = "Dostosuj krycie oraz kolor tła paska przy zmaksymalizowanym oknie.";
            d["tb_lbl_alpha"] = "Intensywność / krycie tła (Alpha 0–100%)";
            d["tb_lbl_tint"] = "Opcjonalny kolor zabarwienia (gdy Eye Sync jest wyłączony)";
            d["tb_btn_pick_color"] = "Wybierz kolor...";

            d["perf_kpi_fps"] = "FPS";
            d["perf_kpi_frame_ms"] = "Czas klatki (ms)";
            d["perf_kpi_cells"] = "Komórki w siatce";
            d["perf_kpi_engine"] = "Status silnika";
            d["engine_active"] = "Aktywne";
            d["engine_idle"] = "Tryb Idle";
            d["engine_game_pause"] = "Pauza w grze";
            d["perf_lbl_language"] = "Język interfejsu (Language)";
            d["lang_auto"] = "Auto (System)";
            d["perf_lbl_monitor"] = "Monitor";
            d["perf_all_monitors"] = "Wszystkie monitory";
            d["perf_monitor_fmt"] = "Monitor {0} ({1}x{2})";
            d["perf_lbl_refresh"] = "Odświeżanie";
            d["perf_sec_opt"] = "Optymalizacja i system";
            d["perf_tg_adaptive"] = "Adaptive Idle FPS (oszczędza CPU w bezruchu)";
            d["perf_tg_reflex"] = "Żywe odruchy na kursor (mrugnięcie i fokus)";
            d["perf_tg_pair"] = "Tryb „Para oczu” (lewe + prawe na 2 monitorach)";
            d["perf_tg_hide_icons"] = "Ukryj ikony pulpitu (czysty minimalistyczny pulpit)";
            d["perf_btn_wake"] = "Testuj budzenie";
            d["perf_tg_wake"] = "Kinowe budzenie oka przy starcie / po grze";
            d["perf_tg_autostart"] = "Uruchamiaj automatycznie ze startem Windows";
            d["perf_sec_uninstall"] = "Odinstalowanie";
            d["perf_desc_uninstall"] = "Usuwa ustawienia, cache, historię skanów, autostart i przywraca ikony oraz pasek Windows 11.";
            d["perf_btn_uninstall"] = "Odinstaluj całkowicie";
            d["uninstall_confirm_title"] = "Odinstaluj Binary Eye";
            d["uninstall_confirm_msg"] = "Czy na pewno chcesz całkowicie odinstalować Binary Eye?\n\nUsunięte zostaną: ustawienia, cache, historia skanów Iris Scannera, autostart i skrót w Menu Start. Ikony pulpitu oraz pasek Windows 11 zostaną przywrócone.";

            d["tray_open_studio"] = "Otwórz Binary Eye Studio";
            d["tray_iris_scanner"] = "Iris Scanner...";
            d["tray_quick_styles"] = "Szybkie style oka";
            d["tray_quick_themes"] = "Szybkie motywy oka";
            d["tray_lashes_on"] = "Rzęsy: WŁ.";
            d["tray_lashes_off"] = "Rzęsy: WYŁ.";
            d["tray_lash_style"] = "Styl rzęs";
            d["tray_charset"] = "Zestaw znaków";
            d["tray_charset_0"] = "Binarny (0 1)";
            d["tray_charset_1"] = "HEX (0-9 A-F)";
            d["tray_charset_2"] = "Kropki / ASCII";
            d["tray_charset_3"] = "Własny tekst";
            d["tray_test_wake"] = "Testuj budzenie oka";
            d["tray_reset_eye"] = "Resetuj oko do początkowej formy";
            d["tray_tb_full_clear"] = "Pasek: 100% przezroczysty (1 klik)";
            d["tray_tb_macos_dock"] = "Pasek: macOS Dock";
            d["tray_exit"] = "Wyłącz tapetę i przywróć pulpit";
            d["tray_uninstall"] = "Odinstaluj całkowicie...";

            d["update_available"] = "Dostępna aktualizacja {0}";
            d["update_download"] = "Pobierz";
            d["update_dismiss"] = "Ukryj";

            return d;
        }

        private static Dictionary<string, string> BuildEn()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["nav_studio"] = "Studio";
            d["nav_colors"] = "Colors & Eye";
            d["nav_iris"] = "Iris Scanner";
            d["nav_taskbar"] = "Win11 Taskbar";
            d["nav_perf"] = "Performance";

            d["zone_pupil"] = "Pupil";
            d["zone_iris"] = "Iris";
            d["zone_sclera"] = "Sclera";
            d["zone_eyelid"] = "Eyelids";

            d["lash_0"] = "Realistic (wisps)";
            d["lash_1"] = "Soft (natural)";
            d["lash_2"] = "Thick / Manga (bold)";
            d["lash_3"] = "Cat eye (Winged)";
            d["lash_4"] = "Cyber / Glowing (Neon)";

            d["tb_state_0"] = "Desktop";
            d["tb_state_1"] = "Visible Window";
            d["tb_state_2"] = "Maximized Window";
            d["tb_state_3"] = "Start Menu Opened";
            d["tb_state_4"] = "Search Opened";
            d["tb_state_5"] = "Battery Saver";

            d["tb_style_0"] = "Clear (100% bright icons)";
            d["tb_style_1"] = "Blur";
            d["tb_style_2"] = "Fluent Glass (Acrylic)";
            d["tb_style_3"] = "Solid Tint";
            d["tb_style_4"] = "Eye Sync Acrylic";
            d["tb_style_5"] = "Default Windows 11 (Normal)";

            d["tip_ac_safe"] = "100% Anti-Cheat Safe: no GetAsyncKeyState, no OpenProcess on games, 0% CPU in fullscreen.";
            d["tip_close_studio"] = "Close Studio window (wallpaper keeps running in background)";
            d["btn_reset_eye"] = "↺  Reset Eye";
            d["btn_exit_wallpaper"] = "⏻  Exit Wallpaper";
            d["badge_game_pause"] = "GAME PAUSE";
            d["badge_idle"] = "IDLE";

            d["studio_quick_styles"] = "Quick Styles (1 click)";
            d["style_0_name"] = "Classic";
            d["style_1_name"] = "Photoreal";
            d["style_2_name"] = "Cyber";
            d["style_3_name"] = "Cat Eye";
            d["style_4_name"] = "OLED Night";
            d["style_0_sub"] = "Red 0/1";
            d["style_1_sub"] = "Max detail";
            d["style_2_sub"] = "Neon cyan";
            d["style_3_sub"] = "Vertical slit";
            d["style_4_sub"] = "Dim 45%";
            d["studio_live_preview"] = "Live Eye Preview";
            d["studio_live_preview_sub"] = "The pupil follows your cursor inside Studio.";
            d["studio_brightness"] = "OLED Brightness (30–100%)";
            d["studio_density"] = "Grid Density";
            d["density_0"] = "Normal";
            d["density_1"] = "High";
            d["density_2"] = "Ultra-HD";
            d["studio_lashes"] = "Eyelashes";
            d["studio_custom_scan"] = "Custom Iris Scan";
            d["studio_popular_themes"] = "Popular Themes";

            d["colors_map_title"] = "Interactive Eye Zone Map";
            d["colors_map_hint"] = "Click directly on the Pupil, Iris, Sclera, or Eyelid.";
            d["colors_btn_palette"] = "Palette...";
            d["colors_btn_default"] = "Default";
            d["colors_btn_save_theme"] = "Save current theme";
            d["colors_btn_del_theme"] = "Delete custom";
            d["colors_themes_title"] = "Themes (16 built-in + custom)";
            d["colors_custom_prefix"] = "Custom";
            d["colors_details_title"] = "Glyphs & Details";
            d["colors_chars_lbl"] = "Eye characters";
            d["charset_0"] = "Binary 0/1";
            d["charset_1"] = "HEX";
            d["charset_2"] = "ASCII";
            d["charset_3"] = "Custom text";
            d["colors_custom_chars_tip"] = "e.g. ANIA or ♡01";
            d["colors_catchlight_lbl"] = "Pupil catchlight";
            d["catchlight_0"] = "Dot";
            d["catchlight_1"] = "Double window";
            d["catchlight_2"] = "None";
            d["colors_backdrop_lbl"] = "Hybrid backdrop (0–45%)";
            d["colors_limbal_lbl"] = "Limbal ring (0–100%)";

            d["pill_custom_scan"] = "Custom scan";
            d["pill_truecolor"] = "TrueColor RGB";
            d["pill_dark_pupil"] = "Dark pupil";
            d["pill_cat_pupil"] = "Cat pupil";
            d["state_on"] = "ON";
            d["state_off"] = "OFF";

            d["iris_btn_load"] = "Load photo...";
            d["iris_btn_rotate"] = "Rotate 90°";
            d["iris_btn_auto"] = "Auto-detect";
            d["iris_btn_reset"] = "Reset";
            d["iris_btn_eraser"] = "Glare eraser";
            d["iris_tip_eraser"] = "Glare mask brush: LMB paints red, Shift+LMB erases. Rotate 90° clears the mask.";
            d["iris_btn_clear_mask"] = "Clear mask";
            d["iris_canvas_hint"] = "Drag circle edges or pupil crosshair • Wheel = zoom • RMB/MMB = pan • Drop JPG/PNG";
            d["iris_tg_active"] = "Custom scan active on wallpaper";
            d["iris_status_need_photo"] = "First load an eye photo and click \"Apply to Wallpaper\".";
            d["iris_seg_live_eye"] = "Live eye 0/1";
            d["iris_seg_disc_360"] = "Iris 360°";
            d["iris_tg_autoclean"] = "Remove lashes & glare (Auto 360°)";
            d["iris_tg_truecolor"] = "Real iris colors (TrueColor)";
            d["iris_tg_cat"] = "Cat pupil (vertical slit)";
            d["iris_tg_dark_pupil"] = "Black pupil as in photo";
            d["iris_tg_sync_pupil"] = "Match pupil color to iris";
            d["iris_lbl_vivid"] = "Iris clarity / brightness";
            d["iris_status_initial"] = "Load an eye photo (JPG/PNG) to begin scanning.";
            d["iris_btn_apply"] = "Apply to Wallpaper";
            d["iris_hist_title"] = "History";
            d["iris_hist_sub"] = "Max 12 photos";
            d["iris_btn_del_hist"] = "Delete selected";
            d["iris_btn_clear_hist"] = "Clear";
            d["iris_status_eraser_on"] = "Eraser active: LMB paints glare (red), Shift+LMB erases.";
            d["iris_ofd_title"] = "Select an eye photo to scan";
            d["iris_ofd_filter"] = "Eye images|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All files|*.*";
            d["iris_status_load_fail"] = "Failed to load the selected image.";
            d["iris_status_loaded_hist"] = "Loaded from history with saved circles.";
            d["iris_status_load_err"] = "Image loading error: {0}";
            d["iris_status_reset"] = "Restored default circle positions.";
            d["iris_status_auto_ok"] = "Auto-detect complete — you can fine-tune the circles manually.";
            d["iris_status_auto_unsure"] = "Auto-detect uncertain — please adjust circles manually.";
            d["iris_status_no_scan"] = "No scanned iris available to apply.";
            d["iris_status_applied"] = "Scan applied to live wallpaper! (custom_iris.bin saved)";
            d["iris_hist_empty"] = "No saved photos — loaded eyes will appear here.";
            d["iris_empty_t1"] = "Click here or drop an eye photo (JPG / PNG)";
            d["iris_empty_t2"] = "A close-up of your eye, a loved one, or a cat";

            d["tb_btn_reconnect"] = "Refresh connection";
            d["tb_tap_waiting"] = "XAML TAP waiting...";
            d["tb_tap_active"] = "XAML TAP active (fills: {0} / strokes: {1})";
            d["tb_tap_no_dll"] = "Missing BinaryEye.TaskbarTap.dll (fallback mode)";
            d["tb_tap_hr"] = "TAP waiting (HR: 0x{0:X8})";
            d["tb_live_state_init"] = "Active state: —";
            d["tb_live_state"] = "Active state: {0} → {1}";
            d["tb_btn_oneclick"] = "1 Click: Full Transparency";
            d["tb_dock_title"] = "Taskbar Icon Animation (macOS Hover)";
            d["tb_tg_macos_anim"] = "Icon magnification animation (macOS Hover)";
            d["tb_desc_macos_anim"] = "Smooth lift and zoom animation on icons when hovered.";
            d["tb_sec_main"] = "Main Taskbar Settings";
            d["tb_hide_all"] = "Hide entire taskbar (with icons & clock)";
            d["tb_hide_all_desc"] = "Makes all taskbar icons, Start button, and clock completely invisible.";
            d["tb_reveal_hover"] = "Reveal taskbar on bottom edge hover";
            d["tb_tg_desktop_clear"] = "Transparent taskbar on desktop";
            d["tb_desc_desktop_clear"] = "Removes taskbar background on the desktop so the full eye shines underneath.";
            d["tb_tg_hide_line"] = "Hide top taskbar border (BackgroundStroke)";
            d["tb_desc_hide_line"] = "Removes the thin horizontal line above the taskbar for a borderless look.";
            d["tb_tg_max_dim"] = "Dim / tint when window is maximized";
            d["tb_desc_max_dim"] = "Adds a translucent backdrop when a window fills the screen for better readability.";
            d["tb_tg_eye_sync"] = "Sync taskbar color with eye (Eye Sync)";
            d["tb_desc_eye_sync"] = "Automatically tints the translucent taskbar using the active eye theme color.";
            d["tb_tg_restore_start"] = "Restore taskbar for Start Menu & Search";
            d["tb_desc_restore_start"] = "Restores a readable taskbar backdrop while Start Menu or Search is open.";
            d["tb_sec_presets"] = "Quick Presets (1 click)";
            d["tb_preset_clean"] = "Clean Eye";
            d["tb_preset_clear"] = "Full Clear";
            d["tb_preset_sync"] = "Eye Color";
            d["tb_preset_default"] = "Windows 11 Default";
            d["tb_sec_adv"] = "Advanced (opacity & tint color)";
            d["tb_adv_hint_off"] = "Enable \"Eye Sync\" or maximized dimming to customize opacity and tint.";
            d["tb_adv_hint_sync"] = "Color is synced automatically from the eye. Use the slider to adjust opacity.";
            d["tb_adv_hint_max"] = "Adjust the opacity and tint color used when a window is maximized.";
            d["tb_lbl_alpha"] = "Background opacity (Alpha 0–100%)";
            d["tb_lbl_tint"] = "Optional tint color (when Eye Sync is off)";
            d["tb_btn_pick_color"] = "Pick color...";

            d["perf_kpi_fps"] = "FPS";
            d["perf_kpi_frame_ms"] = "Frame time (ms)";
            d["perf_kpi_cells"] = "Grid cells";
            d["perf_kpi_engine"] = "Engine status";
            d["engine_active"] = "Active";
            d["engine_idle"] = "Idle Mode";
            d["engine_game_pause"] = "Game Pause";
            d["perf_lbl_language"] = "Interface Language";
            d["lang_auto"] = "Auto (System)";
            d["perf_lbl_monitor"] = "Monitor";
            d["perf_all_monitors"] = "All monitors";
            d["perf_monitor_fmt"] = "Monitor {0} ({1}x{2})";
            d["perf_lbl_refresh"] = "Refresh rate";
            d["perf_sec_opt"] = "Optimization & System";
            d["perf_tg_adaptive"] = "Adaptive Idle FPS (saves CPU when idle)";
            d["perf_tg_reflex"] = "Live cursor reflexes (blinking & focus)";
            d["perf_tg_pair"] = "\"Pair of Eyes\" mode (left + right on 2 monitors)";
            d["perf_tg_hide_icons"] = "Hide desktop icons (clean minimalist desktop)";
            d["perf_btn_wake"] = "Test wake";
            d["perf_tg_wake"] = "Cinematic eye wake-up on start / after game";
            d["perf_tg_autostart"] = "Start automatically with Windows";
            d["perf_sec_uninstall"] = "Uninstall";
            d["perf_desc_uninstall"] = "Removes settings, cache, scan history, autostart, and restores icons and taskbar.";
            d["perf_btn_uninstall"] = "Uninstall completely";
            d["uninstall_confirm_title"] = "Uninstall Binary Eye";
            d["uninstall_confirm_msg"] = "Are you sure you want to completely uninstall Binary Eye?\n\nThis will remove settings, cache, Iris Scanner history, autostart, and the Start Menu shortcut. Desktop icons and the Windows 11 taskbar will be restored.";

            d["tray_open_studio"] = "Open Binary Eye Studio";
            d["tray_iris_scanner"] = "Iris Scanner...";
            d["tray_quick_styles"] = "Quick eye styles";
            d["tray_quick_themes"] = "Quick eye themes";
            d["tray_lashes_on"] = "Eyelashes: ON";
            d["tray_lashes_off"] = "Eyelashes: OFF";
            d["tray_lash_style"] = "Eyelash style";
            d["tray_charset"] = "Character set";
            d["tray_charset_0"] = "Binary (0 1)";
            d["tray_charset_1"] = "HEX (0-9 A-F)";
            d["tray_charset_2"] = "Dots / ASCII";
            d["tray_charset_3"] = "Custom text";
            d["tray_test_wake"] = "Test eye wake-up";
            d["tray_reset_eye"] = "Reset eye to default";
            d["tray_tb_full_clear"] = "Taskbar: 100% transparent (1 click)";
            d["tray_tb_macos_dock"] = "Taskbar: macOS Dock";
            d["tray_exit"] = "Exit wallpaper & restore desktop";
            d["tray_uninstall"] = "Uninstall completely...";

            d["update_available"] = "Update available: {0}";
            d["update_download"] = "Download";
            d["update_dismiss"] = "Dismiss";

            return d;
        }

        private static Dictionary<string, string> BuildEs()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["nav_studio"] = "Estudio";
            d["nav_colors"] = "Colores y Ojo";
            d["nav_iris"] = "Escáner de Iris";
            d["nav_taskbar"] = "Barra Win11";
            d["nav_perf"] = "Rendimiento";

            d["zone_pupil"] = "Pupila";
            d["zone_iris"] = "Iris";
            d["zone_sclera"] = "Esclerótica";
            d["zone_eyelid"] = "Párpados";

            d["lash_0"] = "Realistas (mechones)";
            d["lash_1"] = "Suaves (naturales)";
            d["lash_2"] = "Densas / Manga (intensas)";
            d["lash_3"] = "Ojo de gato (Winged)";
            d["lash_4"] = "Cyber / Neón brillante";

            d["tb_state_0"] = "Escritorio";
            d["tb_state_1"] = "Ventana visible";
            d["tb_state_2"] = "Ventana maximizada";
            d["tb_state_3"] = "Menú Inicio abierto";
            d["tb_state_4"] = "Búsqueda abierta";
            d["tb_state_5"] = "Ahorro de batería";

            d["tb_style_0"] = "Transparente (Clear - iconos claros)";
            d["tb_style_1"] = "Desenfoque (Blur)";
            d["tb_style_2"] = "Cristal Fluent (Acrylic)";
            d["tb_style_3"] = "Color sólido (Tint)";
            d["tb_style_4"] = "Acento del ojo (Eye Sync Acrylic)";
            d["tb_style_5"] = "Predeterminado Windows 11 (Normal)";

            d["tip_ac_safe"] = "100% seguro contra Anti-Cheat: sin GetAsyncKeyState, sin OpenProcess en juegos, 0% CPU en pantalla completa.";
            d["tip_close_studio"] = "Cerrar Estudio (el fondo animado sigue funcionando)";
            d["btn_reset_eye"] = "↺  Restablecer ojo";
            d["btn_exit_wallpaper"] = "⏻  Salir del fondo";
            d["badge_game_pause"] = "PAUSA EN JUEGO";
            d["badge_idle"] = "INACTIVO";

            d["studio_quick_styles"] = "Estilos rápidos (1 clic)";
            d["style_0_name"] = "Clásico";
            d["style_1_name"] = "Fotorreal";
            d["style_2_name"] = "Cyber";
            d["style_3_name"] = "Ojo de gato";
            d["style_4_name"] = "Noche OLED";
            d["style_0_sub"] = "Rojo 0/1";
            d["style_1_sub"] = "Máximo detalle";
            d["style_2_sub"] = "Cian neón";
            d["style_3_sub"] = "Pupila vertical";
            d["style_4_sub"] = "Tenue 45%";
            d["studio_live_preview"] = "Vista previa en vivo";
            d["studio_live_preview_sub"] = "La pupila sigue al cursor dentro de Estudio.";
            d["studio_brightness"] = "Brillo OLED (30–100%)";
            d["studio_density"] = "Densidad de la cuadrícula";
            d["density_0"] = "Normal";
            d["density_1"] = "Alta";
            d["density_2"] = "Ultra-HD";
            d["studio_lashes"] = "Pestañas";
            d["studio_custom_scan"] = "Escaneo propio de iris";
            d["studio_popular_themes"] = "Temas populares";

            d["colors_map_title"] = "Mapa interactivo de zonas del ojo";
            d["colors_map_hint"] = "Haz clic directamente en Pupila, Iris, Esclerótica o Párpado.";
            d["colors_btn_palette"] = "Paleta...";
            d["colors_btn_default"] = "Por defecto";
            d["colors_btn_save_theme"] = "Guardar tema actual";
            d["colors_btn_del_theme"] = "Eliminar propio";
            d["colors_themes_title"] = "Temas (16 incluidos + propios)";
            d["colors_custom_prefix"] = "Propio";
            d["colors_details_title"] = "Caracteres y detalles";
            d["colors_chars_lbl"] = "Caracteres en el ojo";
            d["charset_0"] = "Binario 0/1";
            d["charset_1"] = "HEX";
            d["charset_2"] = "ASCII";
            d["charset_3"] = "Texto propio";
            d["colors_custom_chars_tip"] = "Ej. ANIA o ♡01";
            d["colors_catchlight_lbl"] = "Brillo de pupila";
            d["catchlight_0"] = "Punto";
            d["catchlight_1"] = "Ventana doble";
            d["catchlight_2"] = "Ninguno";
            d["colors_backdrop_lbl"] = "Fondo híbrido (0–45%)";
            d["colors_limbal_lbl"] = "Anillo limbal (0–100%)";

            d["pill_custom_scan"] = "Escaneo propio";
            d["pill_truecolor"] = "TrueColor RGB";
            d["pill_dark_pupil"] = "Pupila negra";
            d["pill_cat_pupil"] = "Pupila felina";
            d["state_on"] = "SÍ";
            d["state_off"] = "NO";

            d["iris_btn_load"] = "Cargar foto...";
            d["iris_btn_rotate"] = "Girar 90°";
            d["iris_btn_auto"] = "Autodetectar";
            d["iris_btn_reset"] = "Restablecer";
            d["iris_btn_eraser"] = "Borrador de reflejos";
            d["iris_tip_eraser"] = "Pincel de máscara: clic izq. pinta en rojo, Shift+clic izq. borra. Girar 90° limpia la máscara.";
            d["iris_btn_clear_mask"] = "Limpiar máscara";
            d["iris_canvas_hint"] = "Arrastra los bordes o la cruz de la pupila • Rueda = zoom • Clic der./central = mover • Suelta JPG/PNG";
            d["iris_tg_active"] = "Escaneo propio activo en el fondo";
            d["iris_status_need_photo"] = "Primero carga una foto del ojo y pulsa «Aplicar al fondo».";
            d["iris_seg_live_eye"] = "Ojo vivo 0/1";
            d["iris_seg_disc_360"] = "Iris 360°";
            d["iris_tg_autoclean"] = "Quitar pestañas y reflejos (Auto 360°)";
            d["iris_tg_truecolor"] = "Colores reales del iris (TrueColor)";
            d["iris_tg_cat"] = "Pupila felina (rendija vertical)";
            d["iris_tg_dark_pupil"] = "Pupila negra como en la foto";
            d["iris_tg_sync_pupil"] = "Ajustar color de pupila al iris";
            d["iris_lbl_vivid"] = "Nitidez / Brillo del iris";
            d["iris_status_initial"] = "Carga una foto de ojo (JPG/PNG) para comenzar el escaneo.";
            d["iris_btn_apply"] = "Aplicar al fondo";
            d["iris_hist_title"] = "Historial";
            d["iris_hist_sub"] = "Máx. 12 fotos";
            d["iris_btn_del_hist"] = "Eliminar seleccionada";
            d["iris_btn_clear_hist"] = "Limpiar";
            d["iris_status_eraser_on"] = "Borrador activo: clic izq. pinta reflejo (rojo), Shift+clic izq. deshace.";
            d["iris_ofd_title"] = "Selecciona una foto de ojo para escanear";
            d["iris_ofd_filter"] = "Imágenes de ojo|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Todos los archivos|*.*";
            d["iris_status_load_fail"] = "No se pudo cargar la imagen seleccionada.";
            d["iris_status_loaded_hist"] = "Cargado del historial con círculos guardados.";
            d["iris_status_load_err"] = "Error al cargar la imagen: {0}";
            d["iris_status_reset"] = "Posición predeterminada de los círculos restaurada.";
            d["iris_status_auto_ok"] = "Autodetección completada — puedes ajustar los círculos manualmente.";
            d["iris_status_auto_unsure"] = "Autodetección insegura — ajusta los círculos manualmente.";
            d["iris_status_no_scan"] = "No hay un iris escaneado para aplicar.";
            d["iris_status_applied"] = "¡Escaneo aplicado al fondo animado! (custom_iris.bin guardado)";
            d["iris_hist_empty"] = "Sin fotos guardadas — los ojos cargados aparecerán aquí.";
            d["iris_empty_t1"] = "Haz clic aquí o suelta una foto de ojo (JPG / PNG)";
            d["iris_empty_t2"] = "Primer plano de tu ojo, un ser querido o un gato";

            d["tb_btn_reconnect"] = "Actualizar conexión";
            d["tb_tap_waiting"] = "XAML TAP en espera...";
            d["tb_tap_active"] = "XAML TAP activo (fondos: {0} / líneas: {1})";
            d["tb_tap_no_dll"] = "Falta BinaryEye.TaskbarTap.dll (modo respaldo)";
            d["tb_tap_hr"] = "TAP en espera (HR: 0x{0:X8})";
            d["tb_live_state_init"] = "Estado activo: —";
            d["tb_live_state"] = "Estado activo: {0} → {1}";
            d["tb_btn_oneclick"] = "1 clic: Transparencia total";
            d["tb_dock_title"] = "Animación de iconos (macOS Hover)";
            d["tb_tg_macos_anim"] = "Animación de ampliación de iconos (macOS Hover)";
            d["tb_desc_macos_anim"] = "Elevación y aumento suave de los iconos al pasar el cursor.";
            d["tb_sec_main"] = "Ajustes principales de la barra";
            d["tb_hide_all"] = "Ocultar toda la barra (iconos y reloj)";
            d["tb_hide_all_desc"] = "Oculta por completo todos los iconos, el botón Inicio y el reloj.";
            d["tb_reveal_hover"] = "Mostrar barra al pasar por el borde inferior";
            d["tb_tg_desktop_clear"] = "Barra transparente en el escritorio";
            d["tb_desc_desktop_clear"] = "Oculta el fondo de la barra en el escritorio para mostrar el ojo completo.";
            d["tb_tg_hide_line"] = "Ocultar línea superior (BackgroundStroke)";
            d["tb_desc_hide_line"] = "Elimina el borde horizontal fino sobre la barra para un aspecto sin marcos.";
            d["tb_tg_max_dim"] = "Oscurecer al maximizar ventana";
            d["tb_desc_max_dim"] = "Añade un fondo translúcido cuando una ventana ocupa toda la pantalla.";
            d["tb_tg_eye_sync"] = "Sincronizar color con el ojo (Eye Sync)";
            d["tb_desc_eye_sync"] = "Tiñe automáticamente la barra translúcida con el color del tema del ojo.";
            d["tb_tg_restore_start"] = "Restaurar barra en Inicio y Búsqueda";
            d["tb_desc_restore_start"] = "Muestra un fondo legible mientras el Menú Inicio o Búsqueda están abiertos.";
            d["tb_sec_presets"] = "Preajustes rápidos (1 clic)";
            d["tb_preset_clean"] = "Ojo limpio";
            d["tb_preset_clear"] = "Transparente";
            d["tb_preset_sync"] = "Color del ojo";
            d["tb_preset_default"] = "Windows 11 normal";
            d["tb_sec_adv"] = "Avanzado (opacidad y color de tinte)";
            d["tb_adv_hint_off"] = "Activa «Eye Sync» o el oscurecimiento al maximizar para ajustar opacidad y tinte.";
            d["tb_adv_hint_sync"] = "El color se toma automáticamente del ojo. Usa el deslizador para la opacidad.";
            d["tb_adv_hint_max"] = "Ajusta la opacidad y el color del fondo con ventanas maximizadas.";
            d["tb_lbl_alpha"] = "Opacidad del fondo (Alpha 0–100%)";
            d["tb_lbl_tint"] = "Color de tinte opcional (con Eye Sync desactivado)";
            d["tb_btn_pick_color"] = "Elegir color...";

            d["perf_kpi_fps"] = "FPS";
            d["perf_kpi_frame_ms"] = "Tiempo de cuadro (ms)";
            d["perf_kpi_cells"] = "Celdas de cuadrícula";
            d["perf_kpi_engine"] = "Estado del motor";
            d["engine_active"] = "Activo";
            d["engine_idle"] = "Modo Inactivo";
            d["engine_game_pause"] = "Pausa en juego";
            d["perf_lbl_language"] = "Idioma de la interfaz";
            d["lang_auto"] = "Auto (Sistema)";
            d["perf_lbl_monitor"] = "Monitor";
            d["perf_all_monitors"] = "Todos los monitores";
            d["perf_monitor_fmt"] = "Monitor {0} ({1}x{2})";
            d["perf_lbl_refresh"] = "Frecuencia";
            d["perf_sec_opt"] = "Optimización y sistema";
            d["perf_tg_adaptive"] = "FPS adaptativos en reposo (ahorra CPU)";
            d["perf_tg_reflex"] = "Reflejos vivos al cursor (parpadeo y enfoque)";
            d["perf_tg_pair"] = "Modo «Par de ojos» (izq. + der. en 2 monitores)";
            d["perf_tg_hide_icons"] = "Ocultar iconos del escritorio";
            d["perf_btn_wake"] = "Probar despertar";
            d["perf_tg_wake"] = "Despertar cinematográfico al iniciar / tras jugar";
            d["perf_tg_autostart"] = "Iniciar automáticamente con Windows";
            d["perf_sec_uninstall"] = "Desinstalar";
            d["perf_desc_uninstall"] = "Elimina ajustes, caché, historial, inicio automático y restaura iconos y barra.";
            d["perf_btn_uninstall"] = "Desinstalar por completo";
            d["uninstall_confirm_title"] = "Desinstalar Binary Eye";
            d["uninstall_confirm_msg"] = "¿Seguro que deseas desinstalar Binary Eye por completo?\n\nSe eliminarán: ajustes, caché, historial de escaneos, inicio automático y acceso directo del Menú Inicio. Se restaurarán los iconos del escritorio y la barra de Windows 11.";

            d["tray_open_studio"] = "Abrir Binary Eye Studio";
            d["tray_iris_scanner"] = "Escáner de Iris...";
            d["tray_quick_styles"] = "Estilos rápidos de ojo";
            d["tray_quick_themes"] = "Temas rápidos de ojo";
            d["tray_lashes_on"] = "Pestañas: SÍ";
            d["tray_lashes_off"] = "Pestañas: NO";
            d["tray_lash_style"] = "Estilo de pestañas";
            d["tray_charset"] = "Conjunto de caracteres";
            d["tray_charset_0"] = "Binario (0 1)";
            d["tray_charset_1"] = "HEX (0-9 A-F)";
            d["tray_charset_2"] = "Puntos / ASCII";
            d["tray_charset_3"] = "Texto propio";
            d["tray_test_wake"] = "Probar despertar del ojo";
            d["tray_reset_eye"] = "Restablecer ojo predeterminado";
            d["tray_tb_full_clear"] = "Barra: 100% transparente (1 clic)";
            d["tray_tb_macos_dock"] = "Barra: macOS Dock";
            d["tray_exit"] = "Salir y restaurar escritorio";
            d["tray_uninstall"] = "Desinstalar por completo...";

            d["update_available"] = "Actualización disponible: {0}";
            d["update_download"] = "Descargar";
            d["update_dismiss"] = "Ocultar";

            return d;
        }

        private static Dictionary<string, string> BuildPtBr()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["nav_studio"] = "Estúdio";
            d["nav_colors"] = "Cores e Olho";
            d["nav_iris"] = "Scanner de Íris";
            d["nav_taskbar"] = "Barra Win11";
            d["nav_perf"] = "Desempenho";

            d["zone_pupil"] = "Pupila";
            d["zone_iris"] = "Íris";
            d["zone_sclera"] = "Esclera";
            d["zone_eyelid"] = "Pálpebras";

            d["lash_0"] = "Realistas (tufos)";
            d["lash_1"] = "Delicados (naturais)";
            d["lash_2"] = "Volumosos / Mangá";
            d["lash_3"] = "Olho de gato (Winged)";
            d["lash_4"] = "Cyber / Neon brilhante";

            d["tb_state_0"] = "Área de trabalho";
            d["tb_state_1"] = "Janela visível";
            d["tb_state_2"] = "Janela maximizada";
            d["tb_state_3"] = "Menu Iniciar aberto";
            d["tb_state_4"] = "Pesquisa aberta";
            d["tb_state_5"] = "Economia de bateria";

            d["tb_style_0"] = "Transparente (Clear - ícones claros)";
            d["tb_style_1"] = "Desfoque (Blur)";
            d["tb_style_2"] = "Vidro Fluent (Acrylic)";
            d["tb_style_3"] = "Cor sólida (Tint)";
            d["tb_style_4"] = "Cor da pupila (Eye Sync Acrylic)";
            d["tb_style_5"] = "Padrão Windows 11 (Normal)";

            d["tip_ac_safe"] = "100% seguro contra Anti-Cheat: sem GetAsyncKeyState, sem OpenProcess em jogos, 0% CPU em tela cheia.";
            d["tip_close_studio"] = "Fechar Estúdio (o papel de parede continua em segundo plano)";
            d["btn_reset_eye"] = "↺  Redefinir olho";
            d["btn_exit_wallpaper"] = "⏻  Desativar";
            d["badge_game_pause"] = "PAUSA EM JOGO";
            d["badge_idle"] = "OCIOSO";

            d["studio_quick_styles"] = "Estilos rápidos (1 clique)";
            d["style_0_name"] = "Clássico";
            d["style_1_name"] = "Fotorreal";
            d["style_2_name"] = "Cyber";
            d["style_3_name"] = "Felino";
            d["style_4_name"] = "Noite OLED";
            d["style_0_sub"] = "Vermelho 0/1";
            d["style_1_sub"] = "Detalhe máximo";
            d["style_2_sub"] = "Ciano neon";
            d["style_3_sub"] = "Pupila vertical";
            d["style_4_sub"] = "Escuro 45%";
            d["studio_live_preview"] = "Prévia do olho ao vivo";
            d["studio_live_preview_sub"] = "A pupila acompanha o cursor dentro do Estúdio.";
            d["studio_brightness"] = "Brilho OLED (30–100%)";
            d["studio_density"] = "Densidade da grade";
            d["density_0"] = "Normal";
            d["density_1"] = "Alta";
            d["density_2"] = "Ultra-HD";
            d["studio_lashes"] = "Cílios";
            d["studio_custom_scan"] = "Íris personalizada";
            d["studio_popular_themes"] = "Temas populares";

            d["colors_map_title"] = "Mapa interativo das zonas do olho";
            d["colors_map_hint"] = "Clique diretamente na Pupila, Íris, Esclera ou Pálpebra.";
            d["colors_btn_palette"] = "Paleta...";
            d["colors_btn_default"] = "Padrão";
            d["colors_btn_save_theme"] = "Salvar tema atual";
            d["colors_btn_del_theme"] = "Excluir próprio";
            d["colors_themes_title"] = "Temas (16 incluídos + próprios)";
            d["colors_custom_prefix"] = "Próprio";
            d["colors_details_title"] = "Caracteres e detalhes";
            d["colors_chars_lbl"] = "Caracteres no olho";
            d["charset_0"] = "Binário 0/1";
            d["charset_1"] = "HEX";
            d["charset_2"] = "ASCII";
            d["charset_3"] = "Texto próprio";
            d["colors_custom_chars_tip"] = "Ex.: ANIA ou ♡01";
            d["colors_catchlight_lbl"] = "Reflexo da pupila";
            d["catchlight_0"] = "Ponto";
            d["catchlight_1"] = "Janela dupla";
            d["catchlight_2"] = "Nenhum";
            d["colors_backdrop_lbl"] = "Fundo híbrido (0–45%)";
            d["colors_limbal_lbl"] = "Anel limbal (0–100%)";

            d["pill_custom_scan"] = "Íris própria";
            d["pill_truecolor"] = "TrueColor RGB";
            d["pill_dark_pupil"] = "Pupila preta";
            d["pill_cat_pupil"] = "Pupila felina";
            d["state_on"] = "LIG.";
            d["state_off"] = "DESL.";

            d["iris_btn_load"] = "Carregar foto...";
            d["iris_btn_rotate"] = "Girar 90°";
            d["iris_btn_auto"] = "Autodetectar";
            d["iris_btn_reset"] = "Redefinir";
            d["iris_btn_eraser"] = "Borracha de brilho";
            d["iris_tip_eraser"] = "Pincel de máscara: botão esq. pinta em vermelho, Shift+esq. apaga. Girar 90° limpa a máscara.";
            d["iris_btn_clear_mask"] = "Limpar máscara";
            d["iris_canvas_hint"] = "Arraste bordas ou a cruz da pupila • Roda = zoom • Botão dir./meio = mover • Solte JPG/PNG";
            d["iris_tg_active"] = "Íris personalizada ativa no papel de parede";
            d["iris_status_need_photo"] = "Primeiro carregue uma foto do olho e clique em «Aplicar no papel de parede».";
            d["iris_seg_live_eye"] = "Olho vivo 0/1";
            d["iris_seg_disc_360"] = "Íris 360°";
            d["iris_tg_autoclean"] = "Remover cílios e reflexos (Auto 360°)";
            d["iris_tg_truecolor"] = "Cores reais da íris (TrueColor)";
            d["iris_tg_cat"] = "Pupila felina (fenda vertical)";
            d["iris_tg_dark_pupil"] = "Pupila preta como na foto";
            d["iris_tg_sync_pupil"] = "Combinar cor da pupila com a íris";
            d["iris_lbl_vivid"] = "Nitidez / Brilho da íris";
            d["iris_status_initial"] = "Carregue uma foto de olho (JPG/PNG) para iniciar.";
            d["iris_btn_apply"] = "Aplicar no papel de parede";
            d["iris_hist_title"] = "Histórico";
            d["iris_hist_sub"] = "Máx. 12 fotos";
            d["iris_btn_del_hist"] = "Remover selecionada";
            d["iris_btn_clear_hist"] = "Limpar";
            d["iris_status_eraser_on"] = "Borracha ativa: esq. pinta reflexo (vermelho), Shift+esq. desfaz.";
            d["iris_ofd_title"] = "Selecione uma foto do olho";
            d["iris_ofd_filter"] = "Imagens de olho|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Todos os arquivos|*.*";
            d["iris_status_load_fail"] = "Não foi possível carregar a imagem selecionada.";
            d["iris_status_loaded_hist"] = "Carregado do histórico com círculos salvos.";
            d["iris_status_load_err"] = "Erro ao carregar imagem: {0}";
            d["iris_status_reset"] = "Posição padrão dos círculos restaurada.";
            d["iris_status_auto_ok"] = "Autodetecção concluída — ajuste os círculos se precisar.";
            d["iris_status_auto_unsure"] = "Autodetecção incerta — ajuste os círculos manualmente.";
            d["iris_status_no_scan"] = "Nenhuma íris escaneada para aplicar.";
            d["iris_status_applied"] = "Aplicado ao papel de parede ao vivo! (custom_iris.bin salvo)";
            d["iris_hist_empty"] = "Nenhuma foto salva — os olhos carregados aparecerão aqui.";
            d["iris_empty_t1"] = "Clique aqui ou solte uma foto de olho (JPG / PNG)";
            d["iris_empty_t2"] = "Close do seu olho, de alguém especial ou de um gato";

            d["tb_btn_reconnect"] = "Atualizar conexão";
            d["tb_tap_waiting"] = "XAML TAP aguardando...";
            d["tb_tap_active"] = "XAML TAP ativo (fundos: {0} / linhas: {1})";
            d["tb_tap_no_dll"] = "BinaryEye.TaskbarTap.dll ausente (modo reserva)";
            d["tb_tap_hr"] = "TAP aguardando (HR: 0x{0:X8})";
            d["tb_live_state_init"] = "Estado ativo: —";
            d["tb_live_state"] = "Estado ativo: {0} → {1}";
            d["tb_btn_oneclick"] = "1 clique: Transparência total";
            d["tb_dock_title"] = "Animação de ícones (macOS Hover)";
            d["tb_tg_macos_anim"] = "Animação de zoom dos ícones (macOS Hover)";
            d["tb_desc_macos_anim"] = "Elevação e zoom suaves nos ícones ao passar o mouse.";
            d["tb_sec_main"] = "Configurações principais da barra";
            d["tb_hide_all"] = "Ocultar toda a barra (ícones e relógio)";
            d["tb_hide_all_desc"] = "Oculta completamente todos os ícones, o botão Iniciar e o relógio.";
            d["tb_reveal_hover"] = "Mostrar barra ao passar na borda inferior";
            d["tb_tg_desktop_clear"] = "Barra transparente na área de trabalho";
            d["tb_desc_desktop_clear"] = "Remove o fundo da barra na área de trabalho para exibir o olho inteiro.";
            d["tb_tg_hide_line"] = "Ocultar linha superior (BackgroundStroke)";
            d["tb_desc_hide_line"] = "Remove a borda fina acima da barra para um visual sem moldura.";
            d["tb_tg_max_dim"] = "Escurecer com janela maximizada";
            d["tb_desc_max_dim"] = "Adiciona fundo translúcido quando uma janela ocupa toda a tela.";
            d["tb_tg_eye_sync"] = "Sincronizar cor com o olho (Eye Sync)";
            d["tb_desc_eye_sync"] = "Colore automaticamente a barra translúcida com a cor do tema do olho.";
            d["tb_tg_restore_start"] = "Restaurar barra no Iniciar e Pesquisa";
            d["tb_desc_restore_start"] = "Mantém um fundo legível quando o Menu Iniciar ou a Pesquisa estão abertos.";
            d["tb_sec_presets"] = "Predefinições rápidas (1 clique)";
            d["tb_preset_clean"] = "Olho limpo";
            d["tb_preset_clear"] = "Totalmente claro";
            d["tb_preset_sync"] = "Cor do olho";
            d["tb_preset_default"] = "Padrão Windows 11";
            d["tb_sec_adv"] = "Avançado (opacidade e cor)";
            d["tb_adv_hint_off"] = "Ative «Eye Sync» ou escurecimento maximizado para ajustar opacidade e cor.";
            d["tb_adv_hint_sync"] = "Cor obtida automaticamente do olho. Use o controle deslizante para opacidade.";
            d["tb_adv_hint_max"] = "Ajuste a opacidade e a cor de fundo quando uma janela está maximizada.";
            d["tb_lbl_alpha"] = "Opacidade do fundo (Alpha 0–100%)";
            d["tb_lbl_tint"] = "Cor de destaque opcional (quando Eye Sync está desligado)";
            d["tb_btn_pick_color"] = "Escolher cor...";

            d["perf_kpi_fps"] = "FPS";
            d["perf_kpi_frame_ms"] = "Tempo de quadro (ms)";
            d["perf_kpi_cells"] = "Células na grade";
            d["perf_kpi_engine"] = "Status do motor";
            d["engine_active"] = "Ativo";
            d["engine_idle"] = "Modo Ocioso";
            d["engine_game_pause"] = "Pausa em jogo";
            d["perf_lbl_language"] = "Idioma da interface";
            d["lang_auto"] = "Auto (Sistema)";
            d["perf_lbl_monitor"] = "Monitor";
            d["perf_all_monitors"] = "Todos os monitores";
            d["perf_monitor_fmt"] = "Monitor {0} ({1}x{2})";
            d["perf_lbl_refresh"] = "Taxa de atualização";
            d["perf_sec_opt"] = "Otimização e sistema";
            d["perf_tg_adaptive"] = "Adaptive Idle FPS (economiza CPU parado)";
            d["perf_tg_reflex"] = "Reflexos ao cursor (piscar e foco)";
            d["perf_tg_pair"] = "Modo «Par de olhos» (esq. + dir. em 2 monitores)";
            d["perf_tg_hide_icons"] = "Ocultar ícones da área de trabalho";
            d["perf_btn_wake"] = "Testar despertar";
            d["perf_tg_wake"] = "Despertar cinematográfico ao iniciar / após jogo";
            d["perf_tg_autostart"] = "Iniciar automaticamente com o Windows";
            d["perf_sec_uninstall"] = "Desinstalação";
            d["perf_desc_uninstall"] = "Remove configurações, cache, histórico, início automático e restaura ícones e barra.";
            d["perf_btn_uninstall"] = "Desinstalar completamente";
            d["uninstall_confirm_title"] = "Desinstalar Binary Eye";
            d["uninstall_confirm_msg"] = "Tem certeza de que deseja desinstalar o Binary Eye completamente?\n\nSerão removidos: configurações, cache, histórico do Iris Scanner, inicialização automática e atalho do Menu Iniciar. Os ícones e a barra do Windows 11 serão restaurados.";

            d["tray_open_studio"] = "Abrir Binary Eye Studio";
            d["tray_iris_scanner"] = "Scanner de Íris...";
            d["tray_quick_styles"] = "Estilos rápidos do olho";
            d["tray_quick_themes"] = "Temas rápidos do olho";
            d["tray_lashes_on"] = "Cílios: LIG.";
            d["tray_lashes_off"] = "Cílios: DESL.";
            d["tray_lash_style"] = "Estilo dos cílios";
            d["tray_charset"] = "Conjunto de caracteres";
            d["tray_charset_0"] = "Binário (0 1)";
            d["tray_charset_1"] = "HEX (0-9 A-F)";
            d["tray_charset_2"] = "Pontos / ASCII";
            d["tray_charset_3"] = "Texto próprio";
            d["tray_test_wake"] = "Testar despertar do olho";
            d["tray_reset_eye"] = "Redefinir olho padrão";
            d["tray_tb_full_clear"] = "Barra: 100% transparente (1 clique)";
            d["tray_tb_macos_dock"] = "Barra: macOS Dock";
            d["tray_exit"] = "Sair e restaurar área de trabalho";
            d["tray_uninstall"] = "Desinstalar completamente...";

            d["update_available"] = "Atualização disponível: {0}";
            d["update_download"] = "Baixar";
            d["update_dismiss"] = "Ocultar";

            return d;
        }

        private static Dictionary<string, string> BuildRu()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["nav_studio"] = "Студия";
            d["nav_colors"] = "Цвета и глаз";
            d["nav_iris"] = "Сканер радужки";
            d["nav_taskbar"] = "Панель Win11";
            d["nav_perf"] = "Производительность";

            d["zone_pupil"] = "Зрачок";
            d["zone_iris"] = "Радужка";
            d["zone_sclera"] = "Склера";
            d["zone_eyelid"] = "Веки";

            d["lash_0"] = "Реалистичные (пучки)";
            d["lash_1"] = "Лёгкие (натуральные)";
            d["lash_2"] = "Густые / Манга";
            d["lash_3"] = "Кошачий глаз (Winged)";
            d["lash_4"] = "Кибер / Неон";

            d["tb_state_0"] = "Рабочий стол";
            d["tb_state_1"] = "Открытое окно";
            d["tb_state_2"] = "Развёрнутое окно";
            d["tb_state_3"] = "Открыто меню Пуск";
            d["tb_state_4"] = "Открыт поиск";
            d["tb_state_5"] = "Экономия заряда";

            d["tb_style_0"] = "Прозрачная (Clear — яркие значки)";
            d["tb_style_1"] = "Размытие (Blur)";
            d["tb_style_2"] = "Стекло Fluent (Acrylic)";
            d["tb_style_3"] = "Сплошной оттенок (Tint)";
            d["tb_style_4"] = "Цвет зрачка (Eye Sync Acrylic)";
            d["tb_style_5"] = "Стандарт Windows 11 (Normal)";

            d["tip_ac_safe"] = "100% безопасно для античитов: без GetAsyncKeyState, без OpenProcess к играм, 0% CPU в полноэкранном режиме.";
            d["tip_close_studio"] = "Закрыть окно Студии (обои продолжат работу в фоне)";
            d["btn_reset_eye"] = "↺  Сбросить глаз";
            d["btn_exit_wallpaper"] = "⏻  Отключить обои";
            d["badge_game_pause"] = "ПАУЗА В ИГРЕ";
            d["badge_idle"] = "ОЖИДАНИЕ";

            d["studio_quick_styles"] = "Быстрые стили (1 клик)";
            d["style_0_name"] = "Классика";
            d["style_1_name"] = "Фотореал";
            d["style_2_name"] = "Кибер";
            d["style_3_name"] = "Кошачий";
            d["style_4_name"] = "Ночь OLED";
            d["style_0_sub"] = "Красный 0/1";
            d["style_1_sub"] = "Макс. детализация";
            d["style_2_sub"] = "Неоновый циан";
            d["style_3_sub"] = "Вертик. зрачок";
            d["style_4_sub"] = "Тёмный 45%";
            d["studio_live_preview"] = "Живой предпросмотр глаза";
            d["studio_live_preview_sub"] = "Зрачок следит за курсором в окне Студии.";
            d["studio_brightness"] = "Яркость OLED (30–100%)";
            d["studio_density"] = "Плотность сетки";
            d["density_0"] = "Обычная";
            d["density_1"] = "Высокая";
            d["density_2"] = "Ultra-HD";
            d["studio_lashes"] = "Ресницы";
            d["studio_custom_scan"] = "Свой скан радужки";
            d["studio_popular_themes"] = "Популярные темы";

            d["colors_map_title"] = "Интерактивная карта зон глаза";
            d["colors_map_hint"] = "Нажмите прямо на Зрачок, Радужку, Склеру или Веко.";
            d["colors_btn_palette"] = "Палитра...";
            d["colors_btn_default"] = "По умолчанию";
            d["colors_btn_save_theme"] = "Сохранить тему";
            d["colors_btn_del_theme"] = "Удалить свою";
            d["colors_themes_title"] = "Темы (16 встроенных + свои)";
            d["colors_custom_prefix"] = "Своя";
            d["colors_details_title"] = "Символы и детали";
            d["colors_chars_lbl"] = "Символы в глазу";
            d["charset_0"] = "Бинарный 0/1";
            d["charset_1"] = "HEX";
            d["charset_2"] = "ASCII";
            d["charset_3"] = "Свой текст";
            d["colors_custom_chars_tip"] = "Напр. ANIA или ♡01";
            d["colors_catchlight_lbl"] = "Блик зрачка";
            d["catchlight_0"] = "Точка";
            d["catchlight_1"] = "Двойное окно";
            d["catchlight_2"] = "Нет";
            d["colors_backdrop_lbl"] = "Гибридная подложка (0–45%)";
            d["colors_limbal_lbl"] = "Лимбальное кольцо (0–100%)";

            d["pill_custom_scan"] = "Свой скан";
            d["pill_truecolor"] = "TrueColor RGB";
            d["pill_dark_pupil"] = "Чёрный зрачок";
            d["pill_cat_pupil"] = "Кошачий зрачок";
            d["state_on"] = "ВКЛ.";
            d["state_off"] = "ВЫКЛ.";

            d["iris_btn_load"] = "Загрузить фото...";
            d["iris_btn_rotate"] = "Повернуть 90°";
            d["iris_btn_auto"] = "Автопоиск";
            d["iris_btn_reset"] = "Сброс";
            d["iris_btn_eraser"] = "Ластик бликов";
            d["iris_tip_eraser"] = "Кисть маски бликов: ЛКМ рисует красным, Shift+ЛКМ стирает. Поворот на 90° очищает маску.";
            d["iris_btn_clear_mask"] = "Очистить маску";
            d["iris_canvas_hint"] = "Перетаскивайте края кругов или крест зрачка • Колесо = зум • ПКМ/СКМ = сдвиг • Перетащите JPG/PNG";
            d["iris_tg_active"] = "Свой скан активен на обоях";
            d["iris_status_need_photo"] = "Сначала загрузите фото глаза и нажмите «Применить к обоям».";
            d["iris_seg_live_eye"] = "Живой глаз 0/1";
            d["iris_seg_disc_360"] = "Радужка 360°";
            d["iris_tg_autoclean"] = "Удалять ресницы и блики (Авто 360°)";
            d["iris_tg_truecolor"] = "Реальные цвета радужки (TrueColor)";
            d["iris_tg_cat"] = "Кошачий зрачок (вертик. щель)";
            d["iris_tg_dark_pupil"] = "Чёрный зрачок как на фото";
            d["iris_tg_sync_pupil"] = "Подобрать цвет зрачка под радужку";
            d["iris_lbl_vivid"] = "Чёткость / Яркость радужки";
            d["iris_status_initial"] = "Загрузите фото глаза (JPG/PNG), чтобы начать сканирование.";
            d["iris_btn_apply"] = "Применить к обоям";
            d["iris_hist_title"] = "История";
            d["iris_hist_sub"] = "Макс. 12 фото";
            d["iris_btn_del_hist"] = "Удалить выбранное";
            d["iris_btn_clear_hist"] = "Очистить";
            d["iris_status_eraser_on"] = "Ластик активен: ЛКМ закрашивает блик (красным), Shift+ЛКМ отменяет.";
            d["iris_ofd_title"] = "Выберите фото глаза для сканирования";
            d["iris_ofd_filter"] = "Изображения глаза|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Все файлы|*.*";
            d["iris_status_load_fail"] = "Не удалось загрузить выбранное изображение.";
            d["iris_status_loaded_hist"] = "Загружено из истории с сохранёнными кругами.";
            d["iris_status_load_err"] = "Ошибка загрузки фото: {0}";
            d["iris_status_reset"] = "Восстановлено положение кругов по умолчанию.";
            d["iris_status_auto_ok"] = "Автопоиск завершён — при необходимости поправьте круги вручную.";
            d["iris_status_auto_unsure"] = "Автопоиск не уверен — настройте круги вручную.";
            d["iris_status_no_scan"] = "Нет отсканированной радужки для применения.";
            d["iris_status_applied"] = "Скан применён к живым обоям! (custom_iris.bin сохранён)";
            d["iris_hist_empty"] = "Нет сохранённых фото — загруженные глаза появятся здесь.";
            d["iris_empty_t1"] = "Нажмите здесь или перетащите фото глаза (JPG / PNG)";
            d["iris_empty_t2"] = "Крупный план вашего глаза, близкого человека или кота";

            d["tb_btn_reconnect"] = "Обновить связь";
            d["tb_tap_waiting"] = "XAML TAP ожидает...";
            d["tb_tap_active"] = "XAML TAP активен (фон: {0} / линии: {1})";
            d["tb_tap_no_dll"] = "Нет BinaryEye.TaskbarTap.dll (резервный режим)";
            d["tb_tap_hr"] = "TAP ожидает (HR: 0x{0:X8})";
            d["tb_live_state_init"] = "Активное состояние: —";
            d["tb_live_state"] = "Активное состояние: {0} → {1}";
            d["tb_btn_oneclick"] = "1 клик: Полная прозрачность";
            d["tb_dock_title"] = "Анимация значков панели (macOS Hover)";
            d["tb_tg_macos_anim"] = "Увеличение значков при наведении (macOS Hover)";
            d["tb_desc_macos_anim"] = "Плавный подъём и увеличение значков под курсором.";
            d["tb_sec_main"] = "Основные настройки панели";
            d["tb_hide_all"] = "Скрыть всю панель (со значками и часами)";
            d["tb_hide_all_desc"] = "Полностью скрывает все значки, кнопку Пуск и часы на панели задач.";
            d["tb_reveal_hover"] = "Показывать панель при наведении на нижний край";
            d["tb_tg_desktop_clear"] = "Прозрачная панель на рабочем столе";
            d["tb_desc_desktop_clear"] = "Убирает фон панели задач, полностью открывая глаз под значками.";
            d["tb_tg_hide_line"] = "Скрыть верхнюю линию (BackgroundStroke)";
            d["tb_desc_hide_line"] = "Убирает тонкую горизонтальную границу над панелью задач.";
            d["tb_tg_max_dim"] = "Затемнять при развёрнутом окне";
            d["tb_desc_max_dim"] = "Добавляет полупрозрачный фон, когда окно занимает весь экран.";
            d["tb_tg_eye_sync"] = "Синхронизация цвета с глазом (Eye Sync)";
            d["tb_desc_eye_sync"] = "Автоматически окрашивает панель в цвет текущей темы глаза.";
            d["tb_tg_restore_start"] = "Возвращать фон для Пуска и Поиска";
            d["tb_desc_restore_start"] = "Делает фон панели читаемым при открытом меню Пуск или Поиске.";
            d["tb_sec_presets"] = "Быстрые пресеты (1 клик)";
            d["tb_preset_clean"] = "Чистый глаз";
            d["tb_preset_clear"] = "Полн. прозрачн.";
            d["tb_preset_sync"] = "Цвет глаза";
            d["tb_preset_default"] = "Стандарт Win11";
            d["tb_sec_adv"] = "Дополнительно (прозрачность и оттенок)";
            d["tb_adv_hint_off"] = "Включите «Eye Sync» или затемнение окна, чтобы настроить прозрачность и цвет.";
            d["tb_adv_hint_sync"] = "Цвет берётся автоматически из глаза. Используйте ползунок для прозрачности.";
            d["tb_adv_hint_max"] = "Настройте прозрачность и оттенок фона для развёрнутых окон.";
            d["tb_lbl_alpha"] = "Непрозрачность фона (Alpha 0–100%)";
            d["tb_lbl_tint"] = "Дополнительный цвет оттенка (когда Eye Sync выключен)";
            d["tb_btn_pick_color"] = "Выбрать цвет...";

            d["perf_kpi_fps"] = "FPS";
            d["perf_kpi_frame_ms"] = "Время кадра (мс)";
            d["perf_kpi_cells"] = "Ячеек в сетке";
            d["perf_kpi_engine"] = "Статус движка";
            d["engine_active"] = "Активно";
            d["engine_idle"] = "Режим Idle";
            d["engine_game_pause"] = "Пауза в игре";
            d["perf_lbl_language"] = "Язык интерфейса";
            d["lang_auto"] = "Авто (Система)";
            d["perf_lbl_monitor"] = "Монитор";
            d["perf_all_monitors"] = "Все мониторы";
            d["perf_monitor_fmt"] = "Монитор {0} ({1}x{2})";
            d["perf_lbl_refresh"] = "Частота";
            d["perf_sec_opt"] = "Оптимизация и система";
            d["perf_tg_adaptive"] = "Adaptive Idle FPS (экономия CPU в простое)";
            d["perf_tg_reflex"] = "Живые рефлексы на курсор (моргание и фокус)";
            d["perf_tg_pair"] = "Режим «Пара глаз» (левый + правый на 2 мониторах)";
            d["perf_tg_hide_icons"] = "Скрыть значки рабочего стола";
            d["perf_btn_wake"] = "Тест пробуждения";
            d["perf_tg_wake"] = "Кинематографичное пробуждение при старте / после игры";
            d["perf_tg_autostart"] = "Запускать автоматически вместе с Windows";
            d["perf_sec_uninstall"] = "Удаление";
            d["perf_desc_uninstall"] = "Удаляет настройки, кэш, историю, автозапуск и восстанавливает значки и панель.";
            d["perf_btn_uninstall"] = "Удалить полностью";
            d["uninstall_confirm_title"] = "Удалить Binary Eye";
            d["uninstall_confirm_msg"] = "Вы уверены, что хотите полностью удалить Binary Eye?\n\nБудут удалены: настройки, кэш, история сканов Iris Scanner, автозапуск и ярлык в меню Пуск. Значки рабочего стола и панель Windows 11 будут восстановлены.";

            d["tray_open_studio"] = "Открыть Binary Eye Studio";
            d["tray_iris_scanner"] = "Сканер радужки...";
            d["tray_quick_styles"] = "Быстрые стили глаза";
            d["tray_quick_themes"] = "Быстрые темы глаза";
            d["tray_lashes_on"] = "Ресницы: ВКЛ.";
            d["tray_lashes_off"] = "Ресницы: ВЫКЛ.";
            d["tray_lash_style"] = "Стиль ресниц";
            d["tray_charset"] = "Набор символов";
            d["tray_charset_0"] = "Бинарный (0 1)";
            d["tray_charset_1"] = "HEX (0-9 A-F)";
            d["tray_charset_2"] = "Точки / ASCII";
            d["tray_charset_3"] = "Свой текст";
            d["tray_test_wake"] = "Тест пробуждения глаза";
            d["tray_reset_eye"] = "Сбросить глаз к стандартному виду";
            d["tray_tb_full_clear"] = "Панель: 100% прозрачная (1 клик)";
            d["tray_tb_macos_dock"] = "Панель: macOS Dock";
            d["tray_exit"] = "Выйти и восстановить рабочий стол";
            d["tray_uninstall"] = "Удалить полностью...";

            d["update_available"] = "Доступно обновление: {0}";
            d["update_download"] = "Скачать";
            d["update_dismiss"] = "Скрыть";

            return d;
        }

        private static Dictionary<string, string> BuildZhCn()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["nav_studio"] = "工作室";
            d["nav_colors"] = "颜色与眼睛";
            d["nav_iris"] = "虹膜扫描仪";
            d["nav_taskbar"] = "Win11 任务栏";
            d["nav_perf"] = "性能与系统";

            d["zone_pupil"] = "瞳孔";
            d["zone_iris"] = "虹膜";
            d["zone_sclera"] = "眼白";
            d["zone_eyelid"] = "眼睑";

            d["lash_0"] = "写实 (簇状)";
            d["lash_1"] = "柔和 (自然)";
            d["lash_2"] = "浓密 / 漫画风";
            d["lash_3"] = "猫眼 (上挑)";
            d["lash_4"] = "赛博 / 霓虹发光";

            d["tb_state_0"] = "桌面";
            d["tb_state_1"] = "可见窗口";
            d["tb_state_2"] = "最大化窗口";
            d["tb_state_3"] = "开始菜单打开";
            d["tb_state_4"] = "搜索打开";
            d["tb_state_5"] = "节电模式";

            d["tb_style_0"] = "全透明 (Clear - 清晰图标)";
            d["tb_style_1"] = "模糊 (Blur)";
            d["tb_style_2"] = "Fluent 亚克力 (Acrylic)";
            d["tb_style_3"] = "纯色半透明 (Tint)";
            d["tb_style_4"] = "瞳孔色同步 (Eye Sync Acrylic)";
            d["tb_style_5"] = "Windows 11 默认 (Normal)";

            d["tip_ac_safe"] = "100% 反作弊安全：不使用 GetAsyncKeyState，不对游戏调用 OpenProcess，全屏游戏 0% CPU。";
            d["tip_close_studio"] = "关闭工作室窗口（动态壁纸将在后台继续运行）";
            d["btn_reset_eye"] = "↺  重置眼睛";
            d["btn_exit_wallpaper"] = "⏻  退出壁纸";
            d["badge_game_pause"] = "游戏暂停";
            d["badge_idle"] = "空闲";

            d["studio_quick_styles"] = "快捷风格（一键切换）";
            d["style_0_name"] = "经典";
            d["style_1_name"] = "写实";
            d["style_2_name"] = "赛博";
            d["style_3_name"] = "猫眼";
            d["style_4_name"] = "OLED 夜间";
            d["style_0_sub"] = "红色 0/1";
            d["style_1_sub"] = "最高细节";
            d["style_2_sub"] = "霓虹青";
            d["style_3_sub"] = "竖瞳";
            d["style_4_sub"] = "暗度 45%";
            d["studio_live_preview"] = "实时预览";
            d["studio_live_preview_sub"] = "瞳孔会在工作室窗口内跟随鼠标移动。";
            d["studio_brightness"] = "OLED 亮度 (30–100%)";
            d["studio_density"] = "网格密度";
            d["density_0"] = "标准";
            d["density_1"] = "高";
            d["density_2"] = "超清 Ultra-HD";
            d["studio_lashes"] = "睫毛";
            d["studio_custom_scan"] = "自定义虹膜扫描";
            d["studio_popular_themes"] = "热门主题";

            d["colors_map_title"] = "交互式眼部区域图";
            d["colors_map_hint"] = "直接点击瞳孔、虹膜、眼白或眼睑。";
            d["colors_btn_palette"] = "调色板...";
            d["colors_btn_default"] = "默认";
            d["colors_btn_save_theme"] = "保存当前主题";
            d["colors_btn_del_theme"] = "删除自定义";
            d["colors_themes_title"] = "主题（16 个内置 + 自定义）";
            d["colors_custom_prefix"] = "自定义";
            d["colors_details_title"] = "字符与细节";
            d["colors_chars_lbl"] = "眼部字符集";
            d["charset_0"] = "二进制 0/1";
            d["charset_1"] = "HEX";
            d["charset_2"] = "ASCII";
            d["charset_3"] = "自定义文本";
            d["colors_custom_chars_tip"] = "例如 ANIA 或 ♡01";
            d["colors_catchlight_lbl"] = "瞳孔高光";
            d["catchlight_0"] = "圆点";
            d["catchlight_1"] = "双窗格";
            d["catchlight_2"] = "无";
            d["colors_backdrop_lbl"] = "混合底纹 (0–45%)";
            d["colors_limbal_lbl"] = "角膜缘暗环 (0–100%)";

            d["pill_custom_scan"] = "自定义扫描";
            d["pill_truecolor"] = "TrueColor 真彩";
            d["pill_dark_pupil"] = "黑色瞳孔";
            d["pill_cat_pupil"] = "猫眼竖瞳";
            d["state_on"] = "开";
            d["state_off"] = "关";

            d["iris_btn_load"] = "加载照片...";
            d["iris_btn_rotate"] = "旋转 90°";
            d["iris_btn_auto"] = "自动检测";
            d["iris_btn_reset"] = "重置";
            d["iris_btn_eraser"] = "高光橡皮擦";
            d["iris_tip_eraser"] = "高光遮罩画笔：左键涂红遮罩，Shift+左键擦除。旋转 90° 会清空遮罩。";
            d["iris_btn_clear_mask"] = "清除遮罩";
            d["iris_canvas_hint"] = "拖动圆环边缘或瞳孔十字 • 滚轮 = 缩放 • 右键/中键 = 拖动 • 拖入 JPG/PNG";
            d["iris_tg_active"] = "在壁纸上启用自定义虹膜";
            d["iris_status_need_photo"] = "请先加载眼睛照片，然后点击“应用到壁纸”。";
            d["iris_seg_live_eye"] = "动态眼 0/1";
            d["iris_seg_disc_360"] = "虹膜 360°";
            d["iris_tg_autoclean"] = "自动去除睫毛与反光 (360°)";
            d["iris_tg_truecolor"] = "保留真实虹膜颜色 (TrueColor)";
            d["iris_tg_cat"] = "猫眼瞳孔（垂直细缝）";
            d["iris_tg_dark_pupil"] = "保留照片中的黑色瞳孔";
            d["iris_tg_sync_pupil"] = "瞳孔颜色匹配虹膜主色";
            d["iris_lbl_vivid"] = "虹膜清晰度 / 亮度";
            d["iris_status_initial"] = "加载眼睛照片 (JPG/PNG) 即可开始扫描。";
            d["iris_btn_apply"] = "应用到壁纸";
            d["iris_hist_title"] = "历史记录";
            d["iris_hist_sub"] = "最多 12 张";
            d["iris_btn_del_hist"] = "删除所选";
            d["iris_btn_clear_hist"] = "清空";
            d["iris_status_eraser_on"] = "橡皮擦已启用：左键标记反光（红色），Shift+左键撤销。";
            d["iris_ofd_title"] = "选择要扫描的眼睛照片";
            d["iris_ofd_filter"] = "眼睛图片|*.jpg;*.jpeg;*.png;*.bmp;*.webp|所有文件|*.*";
            d["iris_status_load_fail"] = "无法加载所选图片。";
            d["iris_status_loaded_hist"] = "已从历史记录加载并恢复圆环位置。";
            d["iris_status_load_err"] = "图片加载错误：{0}";
            d["iris_status_reset"] = "已恢复默认圆环位置。";
            d["iris_status_auto_ok"] = "自动检测完成 — 你可以继续手动微调圆环。";
            d["iris_status_auto_unsure"] = "自动检测不确定 — 请手动调整圆环。";
            d["iris_status_no_scan"] = "没有可应用的虹膜扫描数据。";
            d["iris_status_applied"] = "已应用到动态壁纸！(custom_iris.bin 已保存)";
            d["iris_hist_empty"] = "暂无记录 — 加载的眼睛照片会显示在这里。";
            d["iris_empty_t1"] = "点击此处或拖入眼睛照片 (JPG / PNG)";
            d["iris_empty_t2"] = "支持自己、亲友或猫咪的眼部特写";

            d["tb_btn_reconnect"] = "刷新连接";
            d["tb_tap_waiting"] = "XAML TAP 等待中...";
            d["tb_tap_active"] = "XAML TAP 已激活（背景: {0} / 边线: {1}）";
            d["tb_tap_no_dll"] = "缺少 BinaryEye.TaskbarTap.dll（备用模式）";
            d["tb_tap_hr"] = "TAP 等待中 (HR: 0x{0:X8})";
            d["tb_live_state_init"] = "当前状态：—";
            d["tb_live_state"] = "当前状态：{0} → {1}";
            d["tb_btn_oneclick"] = "一键设置：完全透明";
            d["tb_dock_title"] = "任务栏图标动画 (macOS Hover)";
            d["tb_tg_macos_anim"] = "图标悬停放大动画 (macOS Hover)";
            d["tb_desc_macos_anim"] = "鼠标悬停时平滑抬起并放大任务栏图标。";
            d["tb_sec_main"] = "任务栏主要设置";
            d["tb_hide_all"] = "完全隐藏任务栏（含图标与时钟）";
            d["tb_hide_all_desc"] = "使任务栏上的所有图标、开始按钮和时钟完全不可见。";
            d["tb_reveal_hover"] = "鼠标移至屏幕底边时显示任务栏";
            d["tb_tg_desktop_clear"] = "桌面状态任务栏全透明";
            d["tb_desc_desktop_clear"] = "在桌面移除任务栏背景，完整展示下方的动态眼睛。";
            d["tb_tg_hide_line"] = "隐藏顶部边框线 (BackgroundStroke)";
            d["tb_desc_hide_line"] = "移除任务栏上方的细横线，呈现无边框效果。";
            d["tb_tg_max_dim"] = "窗口最大化时加深背景";
            d["tb_desc_max_dim"] = "窗口占满屏幕时添加半透明底色，提升图标可读性。";
            d["tb_tg_eye_sync"] = "任务栏配色同步眼睛 (Eye Sync)";
            d["tb_desc_eye_sync"] = "自动使用当前眼睛主题色为半透明任务栏着色。";
            d["tb_tg_restore_start"] = "开始菜单与搜索时恢复背景";
            d["tb_desc_restore_start"] = "打开开始菜单或搜索时恢复清晰可读的任务栏背景。";
            d["tb_sec_presets"] = "快捷预设（一键）";
            d["tb_preset_clean"] = "纯净之眼";
            d["tb_preset_clear"] = "完全透明";
            d["tb_preset_sync"] = "眼睛同步色";
            d["tb_preset_default"] = "Win11 默认";
            d["tb_sec_adv"] = "高级（透明度与着色）";
            d["tb_adv_hint_off"] = "开启“Eye Sync”或“窗口最大化加深”后可调整透明度与颜色。";
            d["tb_adv_hint_sync"] = "颜色自动同步自眼睛主题。拖动滑块即可调整不透明度。";
            d["tb_adv_hint_max"] = "调整窗口最大化时任务栏背景的不透明度与颜色。";
            d["tb_lbl_alpha"] = "背景不透明度 (Alpha 0–100%)";
            d["tb_lbl_tint"] = "可选着色（关闭 Eye Sync 时生效）";
            d["tb_btn_pick_color"] = "选择颜色...";

            d["perf_kpi_fps"] = "FPS";
            d["perf_kpi_frame_ms"] = "帧耗时 (ms)";
            d["perf_kpi_cells"] = "网格单元";
            d["perf_kpi_engine"] = "引擎状态";
            d["engine_active"] = "运行中";
            d["engine_idle"] = "空闲模式";
            d["engine_game_pause"] = "游戏暂停";
            d["perf_lbl_language"] = "界面语言 (Language)";
            d["lang_auto"] = "自动（跟随系统）";
            d["perf_lbl_monitor"] = "显示器";
            d["perf_all_monitors"] = "所有显示器";
            d["perf_monitor_fmt"] = "显示器 {0} ({1}x{2})";
            d["perf_lbl_refresh"] = "刷新率";
            d["perf_sec_opt"] = "优化与系统";
            d["perf_tg_adaptive"] = "自适应空闲 FPS（静止时节省 CPU）";
            d["perf_tg_reflex"] = "光标实时反射（眨眼与聚焦）";
            d["perf_tg_pair"] = "“双眼模式”（双屏显示左眼 + 右眼）";
            d["perf_tg_hide_icons"] = "隐藏桌面图标（极简纯净桌面）";
            d["perf_btn_wake"] = "测试唤醒";
            d["perf_tg_wake"] = "启动或退出游戏后播放电影级睁眼动画";
            d["perf_tg_autostart"] = "随 Windows 自动启动";
            d["perf_sec_uninstall"] = "卸载";
            d["perf_desc_uninstall"] = "删除设置、缓存、扫描历史和开机自启，并恢复桌面图标与任务栏。";
            d["perf_btn_uninstall"] = "完全卸载";
            d["uninstall_confirm_title"] = "卸载 Binary Eye";
            d["uninstall_confirm_msg"] = "确定要完全卸载 Binary Eye 吗？\n\n将删除：设置、缓存、虹膜扫描历史记录、开机自启和开始菜单快捷方式。桌面图标与 Windows 11 任务栏将被恢复。";

            d["tray_open_studio"] = "打开 Binary Eye Studio";
            d["tray_iris_scanner"] = "虹膜扫描仪...";
            d["tray_quick_styles"] = "快捷眼睛风格";
            d["tray_quick_themes"] = "快捷眼睛主题";
            d["tray_lashes_on"] = "睫毛：开";
            d["tray_lashes_off"] = "睫毛：关";
            d["tray_lash_style"] = "睫毛样式";
            d["tray_charset"] = "字符集";
            d["tray_charset_0"] = "二进制 (0 1)";
            d["tray_charset_1"] = "HEX (0-9 A-F)";
            d["tray_charset_2"] = "点阵 / ASCII";
            d["tray_charset_3"] = "自定义文本";
            d["tray_test_wake"] = "测试睁眼唤醒";
            d["tray_reset_eye"] = "重置为默认眼睛";
            d["tray_tb_full_clear"] = "任务栏：100% 透明（一键）";
            d["tray_tb_macos_dock"] = "任务栏：macOS Dock";
            d["tray_exit"] = "退出壁纸并恢复桌面";
            d["tray_uninstall"] = "完全卸载...";

            d["update_available"] = "发现新版本：{0}";
            d["update_download"] = "下载";
            d["update_dismiss"] = "隐藏";

            return d;
        }
    }
}
