/*
 * A stand-in for UnityPlayer.so, just faithful enough to exercise the bootstrap.
 *
 * Like the real player it
 *   - loads the Mono runtime with dlopen and finds every function it needs with dlsym
 *     (the bootstrap rewrites this library's import of dlsym to intercept those look-ups);
 *   - keeps a Player.log through fopen64/vfprintf, and prints the odd line to stdout;
 *   - closes stdout on the way out, which the bootstrap is expected to prevent.
 *
 * When the game has a FakeGame_Data/Managed/UnityEngine.dll (the test double in FakeEngine/), the
 * player also loads it into the root domain and calls UnityEngine.FakePlayer.Run, which plays a
 * short session: scenes, frames and a quit. Without that file there is no managed half at all, and
 * the player goes no further than starting the scripting runtime.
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
#include <unistd.h>

typedef void *(*mono_jit_init_version_fn)(const char *domain_name, const char *runtime_version);
typedef void (*mono_jit_parse_options_fn)(int argc, char *argv[]);
typedef void (*mono_debug_init_fn)(int format);
typedef void *(*mono_image_open_from_data_with_name_fn)(char *data, unsigned int length, int need_copy,
                                                        int *status, int reference_only, const char *name);
typedef void (*mono_set_dirs_fn)(const char *assembly_dir, const char *config_dir);
typedef void (*mono_jit_cleanup_fn)(void *domain);
typedef void *(*mono_domain_assembly_open_fn)(void *domain, const char *path);
typedef void *(*mono_assembly_get_image_fn)(void *assembly);
typedef void *(*mono_class_from_name_fn)(void *image, const char *name_space, const char *name);
typedef void *(*mono_class_get_method_from_name_fn)(void *klass, const char *name, int parameter_count);
typedef void *(*mono_runtime_invoke_fn)(void *method, void *target, void **arguments, void **exception);
typedef void (*mono_print_unhandled_exception_fn)(void *exception);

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

/*
 * The managed half of the engine, when the game has one. Returns 0 when there is none to run, or
 * when the session it plays ends normally.
 */
static int play_managed_session(const char *data_directory)
{
    char engine_path[4096];
    snprintf(engine_path, sizeof engine_path, "%s/Managed/UnityEngine.dll", data_directory);
    if (access(engine_path, R_OK) != 0)
        return 0;

    /* Looked up only now, so a game without the file asks the runtime for nothing it did not ask before. */
    mono_domain_assembly_open_fn mono_domain_assembly_open =
        (mono_domain_assembly_open_fn)require("mono_domain_assembly_open");
    mono_assembly_get_image_fn mono_assembly_get_image = (mono_assembly_get_image_fn)require("mono_assembly_get_image");
    mono_class_from_name_fn mono_class_from_name = (mono_class_from_name_fn)require("mono_class_from_name");
    mono_class_get_method_from_name_fn mono_class_get_method_from_name =
        (mono_class_get_method_from_name_fn)require("mono_class_get_method_from_name");
    mono_runtime_invoke_fn mono_runtime_invoke = (mono_runtime_invoke_fn)require("mono_runtime_invoke");
    mono_print_unhandled_exception_fn mono_print_unhandled_exception =
        (mono_print_unhandled_exception_fn)require("mono_print_unhandled_exception");

    void *assembly = mono_domain_assembly_open(root_domain, engine_path);
    if (assembly == NULL) {
        fprintf(stderr, "UnityPlayer: cannot load %s\n", engine_path);
        return 5;
    }
    log_line("Loaded %s\n", engine_path);

    void *player = mono_class_from_name(mono_assembly_get_image(assembly), "UnityEngine", "FakePlayer");
    void *run = player == NULL ? NULL : mono_class_get_method_from_name(player, "Run", 0);
    if (run == NULL) {
        fprintf(stderr, "UnityPlayer: %s has no UnityEngine.FakePlayer.Run()\n", engine_path);
        return 5;
    }

    /* Managed code writes to the terminal unbuffered; let what was printed so far go first. */
    fflush(stdout);

    void *exception = NULL;
    mono_runtime_invoke(run, NULL, NULL, &exception);
    if (exception != NULL) {
        fprintf(stderr, "UnityPlayer: the managed session ended with an unhandled exception\n");
        mono_print_unhandled_exception(exception);
        return 6;
    }

    log_line("Managed session finished\n");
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
    return play_managed_session(data_directory);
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
