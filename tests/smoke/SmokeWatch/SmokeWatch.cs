using Kiln.Events;
using Kiln.Hosting;
using Kiln.Logging;
using Kiln.Modding;

[assembly: Addon(typeof(SmokeWatch.Watch), "Smoke Watch", "1.0.0", "Kiln contributors")]

// First in, so that nothing another addon logs while loading goes by unseen.
[assembly: LoadPriority(int.MinValue)]

namespace SmokeWatch
{
    /// <summary>
    /// Counts the warnings and errors logged during a session and states the totals as the game closes.
    /// Kiln's log file carries the text of each line but not how serious it was (that only shows as a
    /// colour on a terminal), so without this the smoke test could not tell a clean run from one in
    /// which something quietly went wrong.
    /// </summary>
    public sealed class Watch : KilnPlugin
    {
        private int _warnings;
        private int _errors;
        private string _firstProblem;

        public override void OnLoad()
        {
            Kiln.Logging.Log.Written += Count;

            // After every other addon has said its goodbyes: those lines count as well.
            KilnEvents.Quit.Subscribe(Report, int.MaxValue);
        }

        private void Count(LogEntry entry)
        {
            if (entry.Severity == LogSeverity.Info)
                return;

            if (entry.Severity == LogSeverity.Error)
                _errors++;
            else
                _warnings++;

            if (_firstProblem == null)
                _firstProblem = (entry.Tag == null ? "" : "[" + entry.Tag + "] ") + entry.Text;
        }

        private void Report()
        {
            Kiln.Logging.Log.Written -= Count;

            Log.Info("Session over: " + _errors + " error(s) and " + _warnings + " warning(s) were logged.");
            if (_firstProblem != null)
                Log.Info("The first of them: " + _firstProblem);
        }
    }
}
