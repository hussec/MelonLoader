/*
 * The "game": a thin executable that hands over to UnityPlayer.so, as Unity's own launcher does.
 *
 * Environment:
 *   FAKEGAME_PROBE   Path of the bootstrap library. When set, its exported functions are called
 *                    the way the managed core calls them (see probe.c).
 */
#define _GNU_SOURCE
#include <libgen.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <unistd.h>

int UnityPlayerStart(const char *data_directory);
void UnityPlayerShutdown(void);
int probe_bootstrap(const char *bootstrap_path);

int main(int argc, char **argv)
{
    (void)argc;
    (void)argv;

    char executable[PATH_MAX];
    ssize_t length = readlink("/proc/self/exe", executable, sizeof executable - 1);
    if (length < 0)
        return 1;
    executable[length] = '\0';

    char data_directory[PATH_MAX + 32];
    snprintf(data_directory, sizeof data_directory, "%s/FakeGame_Data", dirname(executable));

    int status = UnityPlayerStart(data_directory);
    if (status != 0)
        return status;

    const char *bootstrap = getenv("FAKEGAME_PROBE");
    if (bootstrap != NULL && *bootstrap != '\0')
        status = probe_bootstrap(bootstrap);

    printf("FakeGame: exiting normally\n");
    fflush(stdout);
    UnityPlayerShutdown();
    return status;
}
