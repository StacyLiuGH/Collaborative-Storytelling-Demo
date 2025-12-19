using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class AudioRecorder : MonoBehaviour
{
    public Button startButton;
    public Button stopButton;
    private AudioSource audioSource;
    private string microphone;
    private bool isRecording = false;
    private float[] audioData;
    private int sampleRate = 44100;
    private int recordingCount = 0;
 

    void Start()
    {
        audioSource = gameObject.AddComponent<AudioSource>();

        // Assign button listeners
        startButton.onClick.AddListener(StartAudioRecording);
        stopButton.onClick.AddListener(StopAudioRecording);

        //stopButton.interactable = false; // Stop button should be disabled initially

        Debug.Log("Microphone connecting... ");
    }

    void Update()
    {
        if (isRecording)
        {
            // Collect audio data while recording
            if (audioSource.clip != null)
            {
                int position = Microphone.GetPosition(microphone);
                if (position > 0)
                {
                    audioData = new float[position];
                    audioSource.clip.GetData(audioData, 0);
                }
                Debug.Log("Microphone position: "+ microphone);
            }
        }
    }

    void StartAudioRecording()
    {
        Debug.Log("Start Audio recording...");

        if (!isRecording)
        {
            if (Microphone.devices.Length > 0)
            {
                //audioSource.clip = Microphone.Start(null, false, 300, sampleRate);

                microphone = Microphone.devices[0];
                audioSource.clip = Microphone.Start(microphone, false, 120, sampleRate);
                //audioSource.loop = true;
                //audioSource.Play();

                isRecording = true;
                Debug.Log("Microphone: "+ microphone);
                Debug.Log("Audio recording started.");
            }
            else
            {
                Debug.Log("No microphone connected!");
            }
        }
    }

    void StopAudioRecording()
    {
        Debug.Log("Stop Audio recording...");

        recordingCount = GetFilesCount(Application.dataPath + "/Resources/Audios") + 1; 

        if (isRecording)
        {
            Microphone.End(microphone);
            audioSource.Stop();
            isRecording = false;
 
            Debug.Log("Audio recording stopped.");

            SaveWavFile($"{recordingCount}.wav");
            //recordingCount++; // Increment count for the next recording
        }
    }

    int GetFilesCount(string path)
    {
        int totalFile = 0;
        if (Directory.Exists(path))
        {
            DirectoryInfo dirInfo = new DirectoryInfo(path);
            totalFile += dirInfo.GetFiles("*.wav").Length;
        }
        return totalFile;
    }

    void SaveWavFile(string fileName)
    {
        string filePath = Path.Combine(Application.dataPath + "/Resources/Audios", fileName);

        int sampleCount = audioSource.clip.samples;
        float[] samples = new float[sampleCount];
        audioSource.clip.GetData(samples, 0);

        using (FileStream fileStream = new FileStream(filePath, FileMode.Create))
        {
            using (BinaryWriter binaryWriter = new BinaryWriter(fileStream))
            {
                WriteWavHeader(binaryWriter, sampleCount);
                WriteWavData(binaryWriter, samples);
            }
        }

        Debug.Log($"WAV file saved to: {filePath}");
    }

    void WriteWavHeader(BinaryWriter writer, int sampleCount)
    {
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + sampleCount * 2); // Chunk size
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16); // Subchunk1 size (16 for PCM)
        writer.Write((short)1); // Audio format (1 = PCM)
        writer.Write((short)1); // Number of channels
        writer.Write(sampleRate); // Sample rate
        writer.Write(sampleRate * 2); // Byte rate
        writer.Write((short)2); // Block align
        writer.Write((short)16); // Bits per sample
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(sampleCount * 2); // Subchunk2 size
    }

    void WriteWavData(BinaryWriter writer, float[] samples)
    {
        foreach (float sample in samples)
        {
            short sample16 = (short)(sample * short.MaxValue);
            writer.Write(sample16);
        }
    }
}