/*
 * A stand-in for UnityPlayer.so, just faithful enough to exercise the bootstrap.
 *
 * Like the real player it
 *   - loads the Mono runtime with dlopen and finds every function it needs with dlsym
 *     (the bootstrap rewrites this library's import of dlsym to intercept those look-ups);
 *   - keeps a Player.log through fopen64/vfprintf, and prints the odd line to stdout;
 *   - closes stdout on the way out, which the bootstrap is expected to prevent.
 *
 * Environment:
 *   FAKEGAME_MONO     Mono library to load (default: libmonosgen-2.0.so.1)
 *   FAKEGAME_IL2CPP   Path of an Il2Cpp game library. When set, the player behaves like that of an
 *                     Il2Cpp game instead: no Mono, and a few engine callbacks invoked through
 *                     il2cpp_runtime_invoke, the first scene change among them.
 */
#define _GNU_SOURCE
#define _LARGEFILE64_SOURCE
#include <dlfcn.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef void *(*mono_jit_init_version_fn)(const char *domain_name, const char *runtime_version);
typedef void (*mono_jit_parse_options_fn)(int argc, char *argv[]);
typedef void (*mono_debug_init_fn)(int format);
typedef void *(*mono_image_open_from_data_with_name_fn)(char *data, unsigned int length, int need_copy,
                                                        int *status, int reference_only, const char *name);
typedef void (*mono_set_dirs_fn)(const char *assembly_dir, const char *config_dir);
typedef void (*mono_jit_cleanup_fn)(void *domain);

typedef struct {
    const char *name;
} FakeMethod;

typedef void *(*il2cpp_init_fn)(const char *domain_name);
typedef void *(*il2cpp_runtime_invoke_fn)(const FakeMethod *method, void *target, void **arguments, void **exception);

static FILE *player_log;
static void *mono_library;
static void *root_domain;
static mono_jit_cleanup_fn mono_jit_cleanup;

/* The engine's log file. */
static void log_line(const char *format, ...)
{
    if (player_log == NULL)
        return;

    va_list arguments;
    va_start(arguments, format);
    vfprintf(player_log, format, arguments);
    va_end(arguments);
    fflush(player_log);
}

/* What the engine prints for whoever started it from a terminal. */
static void console_line(const char *format, ...)
{
    va_list arguments;
    va_start(arguments, format);
    vfprintf(stdout, format, arguments);
    va_end(arguments);
}

static void *require_from(void *library, const char *symbol)
{
    void *address = dlsym(library, symbol);
    if (address == NULL) {
        fprintf(stderr, "UnityPlayer: %s is missing from the scripting runtime\n", symbol);
        exit(3);
    }
    return address;
}

static void *require(const char *symbol)
{
    return require_from(mono_library, symbol);
}

static int start_il2cpp(const char *library_path)
{
    void *library = dlopen(library_path, RTLD_LAZY | RTLD_GLOBAL);
    if (library == NULL) {
        fprintf(stderr, "UnityPlayer: cannot load %s: %s\n", library_path, dlerror());
        return 2;
    }

    il2cpp_init_fn il2cpp_init = (il2cpp_init_fn)require_from(library, "il2cpp_init");
    il2cpp_runtime_invoke_fn il2cpp_runtime_invoke =
        (il2cpp_runtime_invoke_fn)require_from(library, "il2cpp_runtime_invoke");

    void *domain = il2cpp_init("IL2CPP Root Domain");
    if (domain == NULL) {
        fprintf(stderr, "UnityPlayer: il2cpp_init failed\n");
        return 4;
    }
    log_line("Il2Cpp domain created at %p\n", domain);

    /* The scene change arrives twice: mods must be started by the first one only. */
    FakeMethod awake = { "Awake" };
    FakeMethod scene_changed = { "Internal_ActiveSceneChanged" };
    il2cpp_runtime_invoke(&awake, NULL, NULL, NULL);
    il2cpp_runtime_invoke(&scene_changed, NULL, NULL, NULL);
    il2cpp_runtime_invoke(&scene_changed, NULL, NULL, NULL);

    int (*invocations)(void) = (int (*)(void))require_from(library, "fake_il2cpp_invocations");
    console_line("UnityPlayer: %d methods invoked\n", invocations());
    return 0;
}

int UnityPlayerStart(const char *data_directory)
{
    char log_path[4096];
    snprintf(log_path, sizeof log_path, "%s/Player.log", data_directory);
    player_log = fopen64(log_path, "w");

    log_line("Initialize engine version: 2022.3.0f1 (fake)\n");

    const char *il2cpp_path = getenv("FAKEGAME_IL2CPP");
    if (il2cpp_path != NULL && *il2cpp_path != '\0')
        return start_il2cpp(il2cpp_path);

    const char *mono_path = getenv("FAKEGAME_MONO");
    if (mono_path == NULL || *mono_path == '\0')
        mono_path = "libmonosgen-2.0.so.1";

    mono_library = dlopen(mono_path, RTLD_LAZY | RTLD_GLOBAL);
    if (mono_library == NULL) {
        fprintf(stderr, "UnityPlayer: cannot load %s: %s\n", mono_path, dlerror());
        return 2;
    }

    /* The real player resolves a few hundred functions this way; these are enough for a start-up. */
    mono_set_dirs_fn mono_set_dirs = (mono_set_dirs_fn)require("mono_set_dirs");
    mono_jit_parse_options_fn mono_jit_parse_options = (mono_jit_parse_options_fn)require("mono_jit_parse_options");
    mono_debug_init_fn mono_debug_init = (mono_debug_init_fn)require("mono_debug_init");
    mono_jit_init_version_fn mono_jit_init_version = (mono_jit_init_version_fn)require("mono_jit_init_version");
    mono_jit_cleanup = (mono_jit_cleanup_fn)require("mono_jit_cleanup");
    (void)(mono_image_open_from_data_with_name_fn)require("mono_image_open_from_data_with_name");
    (void)mono_debug_init;

    /* NULL selects the directories this Mono was built for. */
    mono_set_dirs(NULL, NULL);

    char *jit_options[] = { "--soft-breakpoints" };
    mono_jit_parse_options(1, jit_options);

    root_domain = mono_jit_init_version("Unity Root Domain", "v4.0.30319");
    if (root_domain == NULL) {
        fprintf(stderr, "UnityPlayer: mono_jit_init_version failed\n");
        return 4;
    }

    log_line("Mono domain created at %p\n", root_domain);
    console_line("UnityPlayer: scripting runtime ready\n");
    return 0;
}

void UnityPlayerShutdown(void)
{
    log_line("Shutting down\n");

    if (root_domain != NULL)
        mono_jit_cleanup(root_domain);
    if (player_log != NULL)
        fclose(player_log);

    fclose(stdout);
}
