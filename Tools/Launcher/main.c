#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <wchar.h>
#include <stdio.h>

static int file_exists(const wchar_t *path)
{
    DWORD attributes = GetFileAttributesW(path);
    return attributes != INVALID_FILE_ATTRIBUTES && !(attributes & FILE_ATTRIBUTE_DIRECTORY);
}

static void get_exe_directory(wchar_t *directory, DWORD directory_size)
{
    wchar_t *last_slash;

    directory[0] = L'\0';
    if (GetModuleFileNameW(NULL, directory, directory_size) == 0) {
        return;
    }

    last_slash = wcsrchr(directory, L'\\');
    if (last_slash != NULL) {
        *last_slash = L'\0';
    }
}

static void combine_path(wchar_t *output, DWORD output_size, const wchar_t *directory, const wchar_t *child)
{
    _snwprintf(output, output_size, L"%s\\%s", directory, child);
}

static int find_project_root(const wchar_t *start_directory, wchar_t *project_root, DWORD project_root_size)
{
    wchar_t current[MAX_PATH];
    wchar_t scene_path[MAX_PATH];
    DWORD length = (DWORD)wcslen(start_directory);

    if (length >= MAX_PATH) {
        return 0;
    }

    wcsncpy_s(current, MAX_PATH, start_directory, _TRUNCATE);

    for (int depth = 0; depth < 5; ++depth) {
        combine_path(scene_path, MAX_PATH, current, L"Assets\\Scenes\\Arena.unity");
        if (file_exists(scene_path)) {
            wcsncpy_s(project_root, project_root_size, current, _TRUNCATE);
            return 1;
        }

        wchar_t *last_slash = wcsrchr(current, L'\\');
        if (last_slash == NULL) {
            break;
        }
        *last_slash = L'\0';
    }

    return 0;
}

static int find_game_executable(const wchar_t *project_root, wchar_t *game_executable, DWORD game_executable_size)
{
    static const wchar_t *relative_paths[] = {
        L"ToiletCity.exe",
        L"Build\\Windows\\ToiletCity.exe",
        L"Build\\Windows\\x64\\ToiletCity.exe",
        L"Build\\ToiletCity.exe"
    };

    for (size_t i = 0; i < sizeof(relative_paths) / sizeof(relative_paths[0]); ++i) {
        combine_path(game_executable, game_executable_size, project_root, relative_paths[i]);
        if (file_exists(game_executable)) {
            return 1;
        }
    }

    game_executable[0] = L'\0';
    return 0;
}

static int find_unity_hub(wchar_t *hub_executable, DWORD hub_executable_size)
{
    static const wchar_t *fixed_paths[] = {
        L"C:\\Program Files\\Unity Hub\\Unity Hub.exe",
        L"C:\\Program Files (x86)\\Unity Hub\\Unity Hub.exe"
    };

    for (size_t i = 0; i < sizeof(fixed_paths) / sizeof(fixed_paths[0]); ++i) {
        if (file_exists(fixed_paths[i])) {
            wcsncpy_s(hub_executable, hub_executable_size, fixed_paths[i], _TRUNCATE);
            return 1;
        }
    }

    wchar_t local_app_data[MAX_PATH];
    if (SUCCEEDED(SHGetFolderPathW(NULL, CSIDL_LOCAL_APPDATA, NULL, 0, local_app_data))) {
        combine_path(hub_executable, hub_executable_size, local_app_data, L"Programs\\Unity Hub\\Unity Hub.exe");
        if (file_exists(hub_executable)) {
            return 1;
        }
    }

    wchar_t program_files[MAX_PATH];
    DWORD program_files_length = GetEnvironmentVariableW(L"ProgramFiles", program_files, MAX_PATH);
    if (program_files_length > 0 && program_files_length < MAX_PATH) {
        combine_path(hub_executable, hub_executable_size, program_files, L"Unity Hub\\Unity Hub.exe");
        if (file_exists(hub_executable)) {
            return 1;
        }
    }

    hub_executable[0] = L'\0';
    return 0;
}

static void launch_game(const wchar_t *game_executable)
{
    wchar_t directory[MAX_PATH];
    wchar_t *last_slash;

    wcsncpy_s(directory, MAX_PATH, game_executable, _TRUNCATE);
    last_slash = wcsrchr(directory, L'\\');
    if (last_slash != NULL) {
        *last_slash = L'\0';
    }

    SetCurrentDirectoryW(directory);
    HINSTANCE result = ShellExecuteW(NULL, L"open", game_executable, NULL, directory, SW_SHOWNORMAL);
    if ((INT_PTR)result <= 32) {
        MessageBoxW(NULL,
            L"Не удалось запустить ToiletCity.exe.\n\nПопробуйте запустить файл вручную из папки Build\\Windows.",
            L"Toilet City",
            MB_OK | MB_ICONERROR);
    }
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE previous_instance, LPWSTR command_line, int show_command)
{
    wchar_t executable_directory[MAX_PATH];
    wchar_t project_root[MAX_PATH];
    wchar_t game_executable[MAX_PATH];
    wchar_t hub_executable[MAX_PATH];

    UNREFERENCED_PARAMETER(instance);
    UNREFERENCED_PARAMETER(previous_instance);
    UNREFERENCED_PARAMETER(command_line);
    UNREFERENCED_PARAMETER(show_command);

    get_exe_directory(executable_directory, MAX_PATH);

    if (find_project_root(executable_directory, project_root, MAX_PATH) &&
        find_game_executable(project_root, game_executable, MAX_PATH)) {
        launch_game(game_executable);
        return 0;
    }

    if (!find_project_root(executable_directory, project_root, MAX_PATH)) {
        MessageBoxW(NULL,
            L"Папка проекта Toilet City не найдена.\n\nПоложите ToiletCityLauncher.exe в корень проекта рядом с папкой Assets.",
            L"Toilet City Launcher",
            MB_OK | MB_ICONERROR);
        return 1;
    }

    if (find_unity_hub(hub_executable, MAX_PATH)) {
        wchar_t hub_parameters[MAX_PATH + 2];
        _snwprintf(hub_parameters, MAX_PATH + 2, L"\"%s\"", project_root);
        HINSTANCE result = ShellExecuteW(NULL, L"open", hub_executable, hub_parameters, project_root, SW_SHOWNORMAL);
        if ((INT_PTR)result > 32) {
            return 0;
        }
    }

    int choice = MessageBoxW(NULL,
        L"Готовая ToiletCity.exe ещё не собрана, а Unity Hub не найден.\n\n"
        L"1. Установите Unity Hub и Unity 6000.0.71f1.\n"
        L"2. Откройте этот проект в Unity Hub.\n"
        L"3. В Unity выберите Toilet City → Build Windows x64.\n\n"
        L"Открыть страницу загрузки Unity?",
        L"Toilet City Launcher",
        MB_YESNO | MB_ICONINFORMATION);

    if (choice == IDYES) {
        ShellExecuteW(NULL, L"open", L"https://unity.com/download", NULL, NULL, SW_SHOWNORMAL);
    }

    return 2;
}
