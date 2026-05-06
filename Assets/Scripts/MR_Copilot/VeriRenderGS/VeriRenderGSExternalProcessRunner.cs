using System.Diagnostics;
using System.IO;
using UnityEngine;

public class VeriRenderGSExternalProcessRunner : MonoBehaviour
{
    public string python_executable = "python";
    public string trainer_repo_path = "";
    public string trainer_script_path = "";
    public string dataset_path = "";
    public string output_path = "";
    public string input_ply_path = "";
    public int max_training_steps = 100;
    public string lastCommand = "";
    public int lastExitCode = -1;
    public string lastError = "";

    public bool RunTraining(string roiJsonPath, out string outputPlyPath, out string metricsJsonPath, out string error)
    {
        outputPlyPath = "";
        metricsJsonPath = "";
        error = "";

        if (string.IsNullOrWhiteSpace(python_executable) ||
            string.IsNullOrWhiteSpace(trainer_script_path) ||
            string.IsNullOrWhiteSpace(dataset_path) ||
            string.IsNullOrWhiteSpace(output_path))
        {
            error = "External 3DGS trainer paths are incomplete.";
            lastError = error;
            return false;
        }

        if (!File.Exists(trainer_script_path))
        {
            error = "Trainer script does not exist: " + trainer_script_path;
            lastError = error;
            return false;
        }

        Directory.CreateDirectory(output_path);
        outputPlyPath = Path.Combine(output_path, "output.ply");
        metricsJsonPath = Path.Combine(output_path, "metrics.json");

        string arguments =
            Quote(trainer_script_path) +
            " --dataset " + Quote(dataset_path) +
            " --input_ply " + Quote(input_ply_path) +
            " --roi_json " + Quote(roiJsonPath) +
            " --output " + Quote(output_path) +
            " --steps " + max_training_steps;

        lastCommand = python_executable + " " + arguments;

        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = python_executable,
                Arguments = arguments,
                WorkingDirectory = string.IsNullOrWhiteSpace(trainer_repo_path) ? Application.dataPath : trainer_repo_path,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (Process process = Process.Start(startInfo))
            {
                if (process == null)
                {
                    error = "Failed to start external 3DGS trainer.";
                    lastError = error;
                    return false;
                }

                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();
                lastExitCode = process.ExitCode;
                if (process.ExitCode != 0)
                {
                    error = string.IsNullOrWhiteSpace(stderr) ? "Trainer failed with exit code " + process.ExitCode : stderr;
                    lastError = error;
                    return false;
                }
            }
        }
        catch (System.Exception exception)
        {
            error = exception.Message;
            lastError = error;
            return false;
        }

        lastError = "";
        return true;
    }

    private string Quote(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
    }
}
