using System;
using System.Text;
using Populous.Data.Content;
using Populous.Data.Updates;
using UnityEngine.Networking;

namespace Populous.App.Updates
{
    /// <summary>
    /// Reads <c>version.json</c> from a web address. The request carries nothing about the player or the game; a server only sees
    /// what any download shows (the connection's address).
    /// </summary>
    public sealed class WebVersionSource : IVersionSource
    {
        /// <summary>The file in the public repository. Published games keep asking here: never move it.</summary>
        public const string PublicFile = "https://raw.githubusercontent.com/NightTerror1721/Populous-New-Beginning-Releases/main/version.json";

        private const int TimeoutSeconds = 10;
        private const int MaxBytes = 64 * 1024;

        private readonly string _address;

        /// <summary>A source reading <paramref name="address"/>.</summary>
        public WebVersionSource(string address = PublicFile)
        {
            _address = address ?? throw new ArgumentNullException(nameof(address));
        }

        /// <inheritdoc/>
        public void Ask(Action<VersionInfo> found, Action<string> failed)
        {
            var body = new LimitedText(MaxBytes);
            var request = new UnityWebRequest(_address, UnityWebRequest.kHttpVerbGET, body, null) { timeout = TimeoutSeconds };
            request.SendWebRequest().completed += _ =>
            {
                VersionInfo info = null;
                string error = null;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    error = request.error;
                }
                else
                {
                    try
                    {
                        info = VersionInfoReader.Read(body.Text);
                    }
                    catch (ContentFormatException e)
                    {
                        error = e.Message;
                    }
                }

                request.Dispose();
                if (info != null)
                {
                    found(info);
                }
                else
                {
                    failed(error);
                }
            };
        }

        // Keeps the answer, and gives up on one too long to be ours.
        private sealed class LimitedText : DownloadHandlerScript
        {
            private readonly byte[] _bytes;
            private int _count;

            public LimitedText(int max)
            {
                _bytes = new byte[max];
            }

            public string Text => Encoding.UTF8.GetString(_bytes, 0, _count).TrimStart('\uFEFF');

            protected override bool ReceiveData(byte[] data, int length)
            {
                if (_count + length > _bytes.Length)
                {
                    return false; // the request fails
                }

                Buffer.BlockCopy(data, 0, _bytes, _count, length);
                _count += length;
                return true;
            }
        }
    }
}
