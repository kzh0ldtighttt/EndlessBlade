using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class DiscordTts
{
    private const int SpeakAsync = 1;
    private const int Pcm24Khz16BitMono = 26;

    private static bool IsCableInput(string description)
    {
        return description.StartsWith("CABLE Input", StringComparison.OrdinalIgnoreCase);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.SequenceEqual(new[] { "--test-synthesis" }))
        {
            using (var worker = StartSpeechWorker())
            {
                int packetCount = 0;
                int audioBytes = 0;
                Synthesize(worker, "안녕하세요. 디스코드 음성을 스트리밍하는 테스트입니다.", audio =>
                {
                    packetCount++;
                    audioBytes += audio.Length;
                });
                Synthesize(worker, "반갑습니다.", audio => { });
                return packetCount > 1 && audioBytes >= 24000 ? 0 : 1;
            }
        }

        if (args.SequenceEqual(new[] { "--self-test" }))
        {
            byte[] sample = { 1, 2, 3, 4 };
            dynamic stream = CreateAudioStream(sample);
            return IsCableInput("CABLE Input (VB-Audio Virtual Cable)") &&
                !IsCableInput("Speakers") && !IsCableInput("CABLE Output") &&
                sample.SequenceEqual((byte[])stream.GetData()) ? 0 : 1;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using (var window = new Form())
        {
            window.Text = "디스코드 TTS · 인준";
            window.ClientSize = new Size(440, 52);
            window.MinimumSize = new Size(260, 90);
            window.FormBorderStyle = FormBorderStyle.FixedDialog;
            window.MaximizeBox = false;
            window.StartPosition = FormStartPosition.CenterScreen;
            window.Font = new Font("맑은 고딕", 11);

            var input = new TextBox
            {
                AccessibleName = "읽을 문장",
                Location = new Point(12, 12),
                Width = window.ClientSize.Width - 24
            };
            window.Controls.Add(input);

            dynamic cableVoice = null;
            dynamic localVoice = null;
            Process worker = null;
            window.Shown += (sender, argsUnused) =>
            {
                try
                {
                    worker = StartSpeechWorker();
                }
                catch (InvalidOperationException)
                {
                    // Enter retries startup and shows the error if it persists.
                }
            };
            input.KeyDown += async (sender, key) =>
            {
                if (key.KeyCode != Keys.Enter)
                    return;

                key.SuppressKeyPress = true;
                string line = input.Text.Trim();
                if (line.Length == 0 || input.ReadOnly)
                    return;

                input.ReadOnly = true;
                try
                {
                    if (cableVoice == null)
                    {
                        cableVoice = CreateCableVoice();
                        if (cableVoice == null)
                        {
                            MessageBox.Show(window, "VB-CABLE을 설치하고 Windows에서 CABLE Input을 활성화하세요.", window.Text);
                            return;
                        }
                    }

                    if (localVoice == null)
                    {
                        dynamic defaultVoice = CreateVoice();
                        if (IsCableInput((string)defaultVoice.AudioOutput.GetDescription(0)))
                        {
                            MessageBox.Show(window, "Windows 기본 출력 장치를 스피커 또는 헤드폰으로 선택하세요.", window.Text);
                            return;
                        }
                        localVoice = defaultVoice;
                    }

                    if (worker == null || worker.HasExited)
                    {
                        if (worker != null)
                            worker.Dispose();
                        worker = StartSpeechWorker();
                    }
                    Process activeWorker = worker;
                    await Task.Run(() => Synthesize(activeWorker, line, audio =>
                    {
                        window.Invoke((Action)(() =>
                        {
                            object cableAudio = CreateAudioStream(audio);
                            object localAudio = CreateAudioStream(audio);
                            cableVoice.SpeakStream(cableAudio, SpeakAsync);
                            localVoice.SpeakStream(localAudio, SpeakAsync);
                        }));
                    }));
                    if (!window.IsDisposed)
                        input.Clear();
                }
                catch (Exception error)
                {
                    if (window.IsDisposed)
                        return;

                    if (worker != null && !worker.HasExited)
                        worker.Kill();

                    if (error is COMException)
                    {
                        cableVoice = null;
                        localVoice = null;
                    }

                    MessageBox.Show(window, error.Message, window.Text);
                }
                finally
                {
                    if (!window.IsDisposed)
                        input.ReadOnly = false;
                }
            };

            Application.Run(window);
            if (worker != null)
            {
                if (!worker.HasExited)
                    worker.Kill();
                worker.Dispose();
            }
        }
        return 0;
    }

    private static object CreateCableVoice()
    {
        dynamic voice = CreateVoice();
        dynamic outputs = voice.GetAudioOutputs("", "");
        for (int index = 0; index < (int)outputs.Count; index++)
        {
            dynamic output = outputs.Item(index);
            if (!IsCableInput((string)output.GetDescription(0)))
                continue;

            voice.AudioOutput = output;
            return voice;
        }
        return null;
    }

    private static object CreateVoice()
    {
        return Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", true));
    }

    private static object CreateAudioStream(byte[] audio)
    {
        dynamic stream = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream", true));
        dynamic format = stream.Format;
        format.Type = Pcm24Khz16BitMono;
        stream.Format = format;
        stream.SetData(audio);
        return stream;
    }

    private static Process StartSpeechWorker()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        string python = Path.Combine(directory, "DiscordTTS-Edge-runtime", "Scripts", "python.exe");
        string script = Path.Combine(directory, "edge_speech_injoon.py");
        if (!File.Exists(python) || !File.Exists(script))
            throw new InvalidOperationException("edge-tts 실행 파일이 없습니다. Builds 폴더의 구성 파일을 확인하세요.");

        var settings = new ProcessStartInfo(python, "\"" + script + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };
        return Process.Start(settings);
    }

    private static void Synthesize(Process worker, string line, Action<byte[]> play)
    {
        string encodedLine = Convert.ToBase64String(Encoding.UTF8.GetBytes(line));
        byte[] payload = Encoding.ASCII.GetBytes(encodedLine + "\n");
        Stream input = worker.StandardInput.BaseStream;
        input.Write(payload, 0, payload.Length);
        input.Flush();

        var reader = new BinaryReader(worker.StandardOutput.BaseStream);
        int length;
        bool receivedAudio = false;
        while ((length = reader.ReadInt32()) > 0)
        {
            byte[] audio = reader.ReadBytes(length);
            if (audio.Length != length)
                throw new EndOfStreamException("edge-tts 오디오 연결이 끊겼습니다.");
            play(audio);
            receivedAudio = true;
        }

        if (length < 0 || !receivedAudio)
            throw new InvalidOperationException("edge-tts에서 음성을 받지 못했습니다. 인터넷 연결을 확인하고 다시 시도하세요.");
    }
}
