
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;

namespace Authority
{
    public sealed class NetworkConnection : IDisposable
    {
        private readonly string _networkName;
        private bool _connected;
        private bool _disposed;

        public NetworkConnection(
            string networkName,
            string username,
            string password)
        {
            if (string.IsNullOrWhiteSpace(networkName))
                throw new ArgumentException(
                    "Network path cannot be empty.",
                    nameof(networkName));

            if (string.IsNullOrWhiteSpace(username))
                throw new ArgumentException(
                    "Username cannot be empty.",
                    nameof(username));

            if (password == null)
                throw new ArgumentNullException(nameof(password));

            _networkName = NormalizeNetworkPath(networkName);

            Connect(
                _networkName,
                username,
                password);
        }

        public NetworkConnection(
            string networkName,
            NetworkCredential credentials)
        {
            if (string.IsNullOrWhiteSpace(networkName))
                throw new ArgumentException(
                    "Network path cannot be empty.",
                    nameof(networkName));

            if (credentials == null)
                throw new ArgumentNullException(nameof(credentials));

            _networkName = NormalizeNetworkPath(networkName);

            string username;

            if (string.IsNullOrWhiteSpace(credentials.Domain))
            {
                username = credentials.UserName;
            }
            else
            {
                username =
                    $"{credentials.Domain}\\{credentials.UserName}";
            }

            Connect(
                _networkName,
                username,
                credentials.Password);
        }

        private static string NormalizeNetworkPath(
            string networkName)
        {
            string path = networkName.Trim();

            // Remove trailing slash.
            //
            // \\192.168.60.6\tyxuan2\
            //
            // becomes:
            //
            // \\192.168.60.6\tyxuan2

            path = path.TrimEnd('\\');

            if (!path.StartsWith(@"\\"))
            {
                throw new ArgumentException(
                    "Network path must be a UNC path. " +
                    "Example: \\\\192.168.60.6\\tyxuan2",
                    nameof(networkName));
            }

            return path;
        }

        private void Connect(
            string networkName,
            string username,
            string password)
        {
            int result = ExecuteNetUse(
                networkName,
                username,
                password);

            if (result == 0)
            {
                _connected = true;
                return;
            }

            // 1219 =
            // ERROR_SESSION_CREDENTIAL_CONFLICT
            //
            // There is already a connection to the server
            // using another username.

            if (result == 1219)
            {
                Disconnect(networkName);

                result = ExecuteNetUse(
                    networkName,
                    username,
                    password);

                if (result == 0)
                {
                    _connected = true;
                    return;
                }
            }

            throw new Win32Exception(
                result,
                $"Unable to connect to network share: {networkName}");
        }

        private static int ExecuteNetUse(
            string networkName,
            string username,
            string password)
        {
            using (var process = new Process())
            {
                process.StartInfo =
                    new ProcessStartInfo();

                process.StartInfo.FileName =
                    "net.exe";

                process.StartInfo.UseShellExecute =
                    false;

                process.StartInfo.CreateNoWindow =
                    true;

                process.StartInfo.WindowStyle =
                    ProcessWindowStyle.Hidden;

                process.StartInfo.RedirectStandardOutput =
                    true;

                process.StartInfo.RedirectStandardError =
                    true;

                /*
                 * net use syntax:
                 *
                 * net use \\server\share password
                 *     /user:username
                 */

                process.StartInfo.Arguments =
                    $"use \"{networkName}\" " +
                    $"\"{password}\" " +
                    $"/user:\"{username}\"";

                process.Start();

                string output =
                    process.StandardOutput.ReadToEnd();

                string error =
                    process.StandardError.ReadToEnd();

                process.WaitForExit();

                return process.ExitCode;
            }
        }

        private static void Disconnect(
            string networkName)
        {
            try
            {
                using (var process = new Process())
                {
                    process.StartInfo =
                        new ProcessStartInfo();

                    process.StartInfo.FileName =
                        "net.exe";

                    process.StartInfo.UseShellExecute =
                        false;

                    process.StartInfo.CreateNoWindow =
                        true;

                    process.StartInfo.WindowStyle =
                        ProcessWindowStyle.Hidden;

                    process.StartInfo.RedirectStandardOutput =
                        true;

                    process.StartInfo.RedirectStandardError =
                        true;

                    process.StartInfo.Arguments =
                        $"use \"{networkName}\" /delete /y";

                    process.Start();

                    process.WaitForExit();
                }
            }
            catch
            {
                // Ignore cleanup errors.
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;

            if (_connected)
            {
                Disconnect(_networkName);
                _connected = false;
            }

            GC.SuppressFinalize(this);
        }
    }
}

