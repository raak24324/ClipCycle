using System.Windows.Forms;

namespace ClipCycle;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "system";
    public HotkeyBinding Previous { get; set; } = new() { Modifiers = NativeMethods.ModControl | NativeMethods.ModAlt, VirtualKey = NativeMethods.VkLeft };
    public HotkeyBinding Next { get; set; } = new() { Modifiers = NativeMethods.ModControl | NativeMethods.ModAlt, VirtualKey = NativeMethods.VkRight };
    public HotkeyBinding ShowWindow { get; set; } = new() { Modifiers = NativeMethods.ModControl | NativeMethods.ModAlt, VirtualKey = NativeMethods.VkV };
    public HotkeyBinding PrivateMode { get; set; } = new() { Modifiers = NativeMethods.ModControl | NativeMethods.ModAlt | NativeMethods.ModShift, VirtualKey = NativeMethods.VkP };
    public bool QuickPickerEnabled { get; set; } = false;
    public HotkeyBinding QuickPicker { get; set; } = new() { Modifiers = NativeMethods.ModControl | NativeMethods.ModAlt, VirtualKey = NativeMethods.VkSpace };
    // When enabled, apps listed in ExcludedApps are not captured. The list is empty by default.
    public bool ExclusionsEnabled { get; set; } = true;
    public List<string> ExcludedApps { get; set; } = [];
    // 0 means never; 30 days is the default retention period.
    public int RetentionDays { get; set; } = 30;

    public static AppSettings CreateDefault() => new();

    public AppSettings Clone() => new()
    {
        Language = Language,
        Theme = Theme,
        Previous = Previous.Clone(),
        Next = Next.Clone(),
        ShowWindow = ShowWindow.Clone(),
        PrivateMode = PrivateMode.Clone(),
        QuickPickerEnabled = QuickPickerEnabled,
        QuickPicker = QuickPicker.Clone(),
        ExclusionsEnabled = ExclusionsEnabled,
        ExcludedApps = ExcludedApps?.ToList() ?? [],
        RetentionDays = RetentionDays
    };
}

public sealed class HotkeyBinding
{
    public uint Modifiers { get; set; }
    public uint VirtualKey { get; set; }

    public HotkeyBinding Clone() => new() { Modifiers = Modifiers, VirtualKey = VirtualKey };

    public bool SameAs(HotkeyBinding other) =>
        Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;

    public string ToDisplayString(string language)
    {
        var parts = new List<string>();
        if ((Modifiers & NativeMethods.ModControl) != 0) parts.Add("Ctrl");
        if ((Modifiers & NativeMethods.ModAlt) != 0) parts.Add("Alt");
        if ((Modifiers & NativeMethods.ModShift) != 0) parts.Add("Shift");

        string key = ((Keys)VirtualKey) switch
        {
            Keys.Left => "←",
            Keys.Right => "→",
            Keys.Up => "↑",
            Keys.Down => "↓",
            Keys.PageUp => "Page Up",
            Keys.PageDown => "Page Down",
            Keys.Enter => "Enter",
            Keys.Space => "Space",
            Keys.Escape => "Esc",
            _ => ((Keys)VirtualKey).ToString()
        };

        parts.Add(key);
        return string.Join(" + ", parts);
    }
}

internal static class UiText
{
    private static readonly Dictionary<string, (string En, string Ru)> Strings = new()
    {
        ["windowHeading"] = ("Clipboard History", "История буфера обмена"),
        ["listHeading"] = ("Saved items (pinned first, newest first)", "История (сначала закреплённые записи, затем новые)"),
        ["searchPlaceholder"] = ("Search text, links, or file paths…", "Поиск по тексту, ссылкам и путям…"),
        ["noMatches"] = ("No matching items.", "Совпадений не найдено."),
        ["chooseEntry"] = ("Select an item", "Выберите запись"),
        ["emptyPreview"] = ("The selected item will appear here.", "Здесь появится содержимое выбранной записи."),
        ["imagePreview"] = ("This is a saved image. Select Copy selected to restore it to the clipboard.", "Это сохранённое изображение. Нажмите «Скопировать выбранную запись», чтобы вернуть его в буфер обмена."),
        ["previous"] = ("← Previous", "← Назад"),
        ["next"] = ("Next →", "Вперёд →"),
        ["copySelected"] = ("Copy selected", "Скопировать выбранную запись"),
        ["pinSelected"] = ("Pin selected", "Закрепить запись"),
        ["unpinSelected"] = ("Unpin selected", "Снять закрепление"),
        ["deleteSelected"] = ("Delete selected", "Удалить запись"),
        ["clearHistory"] = ("Clear history", "Очистить историю"),
        ["help"] = ("ClipCycle stays in the system tray when closed. Use the configured shortcuts to navigate history or open this window. Ctrl+V remains the normal paste shortcut.", "При закрытии окна ClipCycle продолжает работать в фоновом режиме. Используйте настроенные сочетания клавиш, чтобы переключаться между записями или открыть главное окно. Ctrl+V работает как обычно."),
        ["notesTitle"] = ("NOTES", "ЗАМЕТКИ"),
        ["notesBody"] = ("• Runs in the background. Closing this window hides it; it does not exit the app. To quit, right-click the ClipCycle icon in the notification area and choose Exit.\r\n• {0}: previous item · {1}: next item · {2}: open the main window.\r\n• {3}: turn private mode on or off ({4}).\r\n• {5}\r\n• Select an item, click Copy selected, then paste with Ctrl+V.", "• ClipCycle работает в фоновом режиме. Крестик скрывает окно, но не закрывает программу. Чтобы полностью завершить работу, щёлкните правой кнопкой мыши по значку ClipCycle в области уведомлений и выберите «Завершить работу».\r\n• {0}: предыдущая запись · {1}: следующая запись · {2}: открыть главное окно.\r\n• {3}: включить или выключить приватный режим ({4}).\r\n• {5}\r\n• Выберите запись и нажмите «Скопировать выбранную запись», затем вставьте её с помощью Ctrl+V."),
        ["quickPickerNoteOn"] = ("Quick Picker: {0}", "Быстрый выбор: {0}"),
        ["quickPickerNoteOff"] = ("Quick Picker is disabled. Enable it on the Shortcuts tab in Settings and save to use {0}.", "Быстрое окно выбора выключено. Чтобы использовать сочетание {0}, включите его на вкладке «Горячие клавиши» и нажмите «Сохранить»."),
        ["quickPickerEnabledStatus"] = ("Quick Picker is enabled. Press {0} to open it.", "Быстрое окно выбора включено. Нажмите {0}, чтобы открыть его."),
        ["quickPickerDisabledStatus"] = ("Quick Picker is disabled.", "Быстрое окно выбора выключено."),
        ["settings"] = ("Settings", "Настройки"),
        ["settingsTitle"] = ("ClipCycle settings", "Настройки ClipCycle"),
        ["hotkeys"] = ("Keyboard shortcuts", "Горячие клавиши"),
        ["previousAction"] = ("Previous item", "Предыдущая запись"),
        ["nextAction"] = ("Next item", "Следующая запись"),
        ["showAction"] = ("Open ClipCycle window", "Открыть окно ClipCycle"),
        ["privateAction"] = ("Toggle private mode", "Переключить приватный режим"),
        ["quickPickerAction"] = ("Open compact Quick Picker", "Открыть быстрое окно выбора"),
        ["quickPickerEnabled"] = ("Enable compact Quick Picker (OFF by default)", "Включить быстрое окно выбора (по умолчанию выключено)"),
        ["captureHint"] = ("Click the button next to an action, then press a new combination using Ctrl, Alt, or Shift. Press Esc to cancel.\r\nQuick Picker is OFF by default. Enable it using the switch below and click Save before using its shortcut. Private mode starts OFF each time ClipCycle launches.", "Нажмите кнопку рядом с действием, затем задайте новое сочетание с Ctrl, Alt или Shift. Нажмите Esc, чтобы отменить ввод.\r\nБыстрое окно выбора по умолчанию выключено. Чтобы использовать его сочетание клавиш, включите переключатель ниже и нажмите «Сохранить». Приватный режим автоматически выключается при каждом запуске ClipCycle."),
        ["capturePrompt"] = ("Press shortcut… (Esc to cancel)", "Нажмите клавиши… (Esc — отмена)"),
        ["language"] = ("Language", "Язык"),
        ["appearance"] = ("Appearance", "Внешний вид"),
        ["theme"] = ("Theme", "Тема"),
        ["themeLight"] = ("Light", "Светлая"),
        ["themeDark"] = ("Dark", "Тёмная"),
        ["themeSystem"] = ("System", "Системная"),
        ["reset"] = ("Reset keys", "Сбросить сочетания"),
        ["save"] = ("Save", "Сохранить"),
        ["cancel"] = ("Cancel", "Отмена"),
        ["invalidHotkey"] = ("Use at least one modifier: Ctrl, Alt, or Shift.", "В сочетании должна быть хотя бы одна клавиша-модификатор: Ctrl, Alt или Shift."),
        ["duplicateHotkeys"] = ("Each action must have a different shortcut.", "Для каждого действия задайте своё сочетание клавиш."),
        ["hotkeyConflict"] = ("Windows could not register one or more shortcuts. They may already be used by another application. Previous settings have been restored.", "Не удалось зарегистрировать одно или несколько сочетаний клавиш. Возможно, они уже используются другой программой. Изменения не сохранены, восстановлены прежние сочетания."),
        ["itemsCount"] = ("Items: {0}/{1}", "Записей: {0} из {1}"),
        ["trayOpen"] = ("Open ClipCycle", "Открыть ClipCycle"),
        ["trayExit"] = ("Exit", "Завершить работу"),
        ["statusReady"] = ("ClipCycle is running in the background.", "ClipCycle работает в фоновом режиме."),
        ["statusEmpty"] = ("History is empty. Copy some text, a file, or an image first.", "История пока пуста. Скопируйте текст, файл или изображение, чтобы добавить первую запись."),
        ["statusSelected"] = ("Selected item {0} of {1}. You can now paste it with Ctrl+V.", "Выбрана запись {0} из {1}. Нажмите Ctrl+V, чтобы вставить её."),
        ["statusDeleted"] = ("Item deleted.", "Запись удалена."),
        ["statusPinned"] = ("Item pinned to the top of the list.", "Запись закреплена в верхней части списка."),
        ["statusUnpinned"] = ("Item unpinned.", "Закрепление снято."),
        ["historyFullPinned"] = ("History is full and every saved item is pinned. Unpin an item to save new copies.", "История заполнена, и все записи закреплены. Снимите закрепление хотя бы с одной записи, чтобы продолжить сохранять новые элементы."),
        ["statusPrivateOn"] = ("Private mode ON — new clipboard items will not be saved.", "Приватный режим включён — новые элементы буфера обмена не сохраняются."),
        ["statusPrivateOff"] = ("Private mode OFF — clipboard history recording resumed.", "Приватный режим выключен — сохранение истории возобновлено."),
        ["privateStatusOn"] = ("● PRIVATE MODE: ON", "● ПРИВАТНЫЙ РЕЖИМ: ВКЛЮЧЁН"),
        ["privateStatusOff"] = ("Private mode: OFF", "Приватный режим: ВЫКЛЮЧЕН"),
        ["statusCleared"] = ("History cleared. The system clipboard was not changed.", "История очищена. Системный буфер обмена не изменён."),
        ["clearConfirm"] = ("Delete all saved history? This cannot be undone.", "Удалить всю историю буфера обмена? Это действие нельзя отменить."),
        ["clearTitle"] = ("Clear history", "Очистить историю"),
        ["itemsText"] = ("Text", "Текст"),
        ["itemsImage"] = ("Image", "Изображение"),
        ["itemsFiles"] = ("Files", "Файлы"),
        ["imageType"] = ("Image · {0}", "Изображение · {0}"),
        ["filesType"] = ("Files · {0} · {1}", "Файлы · {0} · {1}"),
        ["textType"] = ("Text · {0}", "Текст · {0}"),
        ["filterAll"] = ("All types", "Все типы"),
        ["filterText"] = ("Text", "Текст"),
        ["filterLinks"] = ("Links", "Ссылки"),
        ["filterImages"] = ("Images", "Изображения"),
        ["filterFiles"] = ("Files", "Файлы"),
        ["captureTab"] = ("History & cleanup", "Сохранение и автоочистка"),
        ["exclusionsGroup"] = ("App exclusions", "Приложения-исключения"),
        ["retentionGroup"] = ("Automatic history cleanup", "Автоочистка истории"),
        ["generalTab"] = ("General", "Общие"),
        ["shortcutsTab"] = ("Shortcuts", "Горячие клавиши"),
        ["backupTab"] = ("Backup", "Резервное копирование"),
        ["excludeAppsEnabled"] = ("Use the app exclusion list", "Включить список исключений"),
        ["exclusionExplanation"] = ("ClipCycle saves copies from every app by default. Add an app below if you do not want its copied content saved.", "По умолчанию ClipCycle сохраняет содержимое буфера из всех приложений. Добавьте приложение в список ниже, чтобы не сохранять данные, скопированные в нём."),
        ["appNameHint"] = ("App process name, e.g. chrome, msedge, discord:", "Имя процесса приложения (например, chrome, msedge или discord):"),
        ["addApp"] = ("Add", "Добавить"),
        ["removeApp"] = ("Remove selected", "Удалить выбранное приложение"),
        ["retention"] = ("Automatically delete unpinned history entries after:", "Удалять незакреплённые записи через:"),
        ["retentionHint"] = ("Pinned entries are never removed by automatic cleanup.", "Автоматическая очистка не удаляет закреплённые записи."),
        ["never"] = ("Never", "Никогда"),
        ["day1"] = ("1 day", "1 день"),
        ["days7"] = ("7 days", "7 дней"),
        ["days30"] = ("30 days", "30 дней"),
        ["days90"] = ("90 days", "90 дней"),
        ["days365"] = ("365 days", "365 дней"),
        ["backupDescription"] = ("A backup includes clipboard history, pinned status, source app names, saved images, and app settings. Restoring a backup replaces the current history and settings.", "В резервную копию входят история буфера обмена, отметки о закреплении, названия приложений-источников, сохранённые изображения и настройки программы. При восстановлении текущая история и настройки будут заменены."),
        ["exportBackup"] = ("Export backup…", "Создать резервную копию…"),
        ["restoreBackup"] = ("Restore backup…", "Восстановить резервную копию…"),
        ["backupSaved"] = ("Backup exported successfully.", "Резервная копия успешно создана."),
        ["backupRestored"] = ("Backup restored successfully.", "Резервная копия успешно восстановлена."),
        ["backupRestoreConfirm"] = ("Restore this backup? It will replace the current clipboard history and settings.", "Восстановить эту резервную копию? Текущая история буфера обмена и настройки программы будут заменены."),
        ["backupTitle"] = ("ClipCycle backup", "Резервное копирование ClipCycle"),
        ["backupError"] = ("The backup could not be processed: ", "Не удалось обработать резервную копию: "),
        ["quickPickerTitle"] = ("Quick Picker", "Быстрый выбор"),
        ["quickPickerSearch"] = ("Search history…", "Поиск в истории…"),
        ["quickPickerCopy"] = ("Copy to clipboard", "Скопировать в буфер обмена"),
        ["quickPickerHint"] = ("Enter or double-click to copy · Esc to close", "Enter или двойной щелчок — скопировать выбранную запись · Esc — закрыть окно"),
        ["sourceApp"] = ("Source app: {0}", "Скопировано из приложения: {0}"),
        ["statusExcluded"] = ("Copy ignored because this app is on the exclusion list.", "Копирование не сохранено: для этого приложения включено исключение."),
        ["statusExpired"] = ("Removed {0} expired unpinned item(s).", "Удалено записей с истёкшим сроком хранения: {0}."),
        ["exportDialog"] = ("Export ClipCycle backup", "Экспорт резервной копии ClipCycle"),
        ["importDialog"] = ("Restore ClipCycle backup", "Восстановить резервную копию ClipCycle")
    };

    public static string Get(string language, string key)
    {
        if (!Strings.TryGetValue(key, out var value)) return key;
        return language == "ru" ? value.Ru : value.En;
    }
}
