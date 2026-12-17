using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Mahjong.Updater.Editor
{

/// <summary>
/// UPM bootstrap package. Keeps this play-only clone in sync with
/// GitHub, with no manual
/// git commands. Once per editor session it fetches origin/main,
/// compares commit hashes, and does nothing when they match. When
/// they differ, tracked files are hard-reset to origin/main because
/// Unity and MahjongSetup rewrite tracked project files on import,
/// which can block a soft pull forever and leave old code running.
/// Untracked files, the Library folder and PlayerPrefs saves are
/// not touched by reset --hard. All git work runs on a background
/// thread with timeouts, so the editor never hangs on the network.
/// </summary>
[InitializeOnLoad]
public static class MahjongAutoUpdate
{
    private const string SessionKey = "MahjongAutoUpdateRan";
    private const string RepoUrl =
        "https://github.com/Art010102/mahjong-unity-android.git";

    private sealed class Result
    {
        public string Message;
        public bool Failed;
        public bool Updated;
    }

    private static readonly ConcurrentQueue<Result> Pending =
        new ConcurrentQueue<Result>();
    private static volatile bool _running;
    private static DateTime _waitDeadline;

    static MahjongAutoUpdate()
    {
        EditorApplication.update += DrainResults;
        EditorApplication.delayCall += () =>
        {
            // SessionState survives the domain reload that an
            // update itself triggers, so this runs once per editor
            // session instead of looping after every compile.
            if (SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);
            _waitDeadline = DateTime.UtcNow.AddMinutes(2);
            EditorApplication.update += WaitToPull;
        };
    }

    private static void WaitToPull()
    {
        // Right after the package is added from a git URL, Unity
        // may still be resolving packages or compiling. Wait for a
        // quiet editor instead of resetting files mid-import.
        bool busy = EditorApplication.isCompiling ||
                    EditorApplication.isUpdating;
        if (busy && DateTime.UtcNow < _waitDeadline) return;
        EditorApplication.update -= WaitToPull;
        Pull();
    }

    [MenuItem("Mahjong/Update From GitHub")]
    public static void Pull()
    {
        if (_running) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Mahjong: update skipped while Play mode " +
                             "is active. Stop Play, then use Mahjong, " +
                             "Update From GitHub.");
            return;
        }

        string root = Directory.GetParent(Application.dataPath).FullName;
        if (!Directory.Exists(Path.Combine(root, ".git")) &&
            !File.Exists(Path.Combine(root, ".git")))
        {
            Debug.Log("Mahjong: project is not a git clone, " +
                      "auto-update skipped.");
            return;
        }

        _running = true;
        Task.Run(() =>
        {
            try
            {
                string git = FindGit();
                if (git == null)
                {
                    Enqueue("Mahjong: UPDATE FAILED, git was not found. " +
                            "Install Git for Windows, then reopen the " +
                            "project. The project was NOT updated.", true, false);
                    return;
                }

                string origin = Git(git, root, "remote get-url origin", 15000, out int c0);
                if (c0 != 0)
                {
                    string add = Git(git, root, "remote add origin " + RepoUrl, 15000, out int cAdd);
                    if (cAdd != 0)
                    {
                        Enqueue("Mahjong: UPDATE FAILED, git remote origin " +
                                "is missing and could not be added. The " +
                                "project was NOT updated. git said: " +
                                Trim(add), true, false);
                        return;
                    }
                }
                else if (origin.IndexOf("mahjong-unity-android",
                             StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Enqueue("Mahjong: UPDATE FAILED, git remote origin " +
                            "points somewhere else: " + Trim(origin) +
                            ". The project was NOT updated.", true, false);
                    return;
                }

                string before = Git(git, root, "rev-parse HEAD", 15000, out int c1);
                string fetch = Git(git, root, "fetch origin main", 45000, out int c2);
                if (c1 != 0 || c2 != 0)
                {
                    Enqueue("Mahjong: UPDATE FAILED while fetching from " +
                            "GitHub. The project was NOT updated. git said: " +
                            Trim(before + " " + fetch), true, false);
                    return;
                }

                string remote = Git(git, root, "rev-parse origin/main", 15000, out int c3);
                if (c3 != 0)
                {
                    Enqueue("Mahjong: UPDATE FAILED, origin/main was not " +
                            "found. The project was NOT updated. git said: " +
                            Trim(remote), true, false);
                    return;
                }

                before = Trim(before);
                remote = Trim(remote);
                if (string.Equals(before, remote, StringComparison.OrdinalIgnoreCase))
                {
                    Enqueue("Mahjong: project is up to date with GitHub " +
                            "at " + Short(before) + ".", false, false);
                    return;
                }

                string reset = Git(git, root, "reset --hard origin/main", 30000, out int c4);
                if (c4 != 0)
                {
                    Enqueue("Mahjong: UPDATE FAILED while syncing " +
                            Short(before) + " to " + Short(remote) +
                            ". The project was NOT updated. git said: " +
                            Trim(reset), true, false);
                    return;
                }

                Enqueue("Mahjong: project updated from GitHub " +
                        Short(before) + " to " + Short(remote) +
                        ". Unity is refreshing assets, wait for the " +
                        "compile to finish before Play.", false, true);
            }
            catch (Exception e)
            {
                Enqueue("Mahjong: UPDATE FAILED, could not run git: " +
                        e.Message + ". The project was NOT updated.",
                        true, false);
            }
            finally
            {
                _running = false;
            }
        });
    }

    private static void Enqueue(string message, bool failed, bool updated)
    {
        Pending.Enqueue(new Result
        {
            Message = message,
            Failed = failed,
            Updated = updated
        });
    }

    private static void DrainResults()
    {
        Result result;
        while (Pending.TryDequeue(out result))
        {
            if (result.Failed)
                Debug.LogError(result.Message);
            else
                Debug.Log(result.Message);

            if (result.Updated)
                AssetDatabase.Refresh();
        }
    }

    private static string FindGit()
    {
        string pathVariable = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (string folder in pathVariable.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(folder)) continue;
            foreach (string name in new[] { "git.exe", "git" })
            {
                string candidate = Path.Combine(folder.Trim(), name);
                if (File.Exists(candidate)) return candidate;
            }
        }

        foreach (string variable in new[] { "ProgramFiles", "ProgramFiles(x86)", "LOCALAPPDATA" })
        {
            string baseFolder = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrEmpty(baseFolder)) continue;
            foreach (string relative in new[]
                     {
                         @"Git\cmd\git.exe",
                         @"Git\bin\git.exe",
                         @"Programs\Git\cmd\git.exe"
                     })
            {
                string candidate = Path.Combine(baseFolder, relative);
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    private static string Git(string git, string root, string arguments,
        int timeoutMilliseconds, out int exitCode)
    {
        var start = new ProcessStartInfo
        {
            FileName = git,
            Arguments = arguments,
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using (Process process = Process.Start(start))
        {
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeoutMilliseconds))
            {
                try { process.Kill(); }
                catch { /* The timeout result below is what matters. */ }
                process.WaitForExit(2000);
                exitCode = -1;
                return "git timed out after " +
                       (timeoutMilliseconds / 1000) + " seconds: git " + arguments;
            }

            Task.WaitAll(new Task[] { stdout, stderr }, 5000);
            exitCode = process.ExitCode;
            string output = "";
            if (stdout.IsCompleted) output += stdout.Result;
            if (stderr.IsCompleted) output += stderr.Result;
            return output.Trim();
        }
    }

    private static string Trim(string text)
    {
        return string.IsNullOrEmpty(text) ? "" : text.Trim();
    }

    private static string Short(string hash)
    {
        hash = Trim(hash);
        return hash.Length > 8 ? hash.Substring(0, 8) : hash;
    }
}
}
