using OpenAI;
using UnityEngine.Networking;
using System.Text;
using System.Linq;
using System.Threading.Tasks; //brings Task and all async tools into scope

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using System.Text.RegularExpressions;

using System.Net; //allow changing TLS 
using System.Net.Http;
using System.Net.Http.Headers;


public class VideoManager : MonoBehaviour
{
    public VideoPlayer videoPlayer;
    private AudioClip playAudioClip;
    public AudioSource audioSource;
    public Dropdown videoDropdown;
    public Button queueButton;
    public Button playButton;
    public Button removeButton;
    public Button backButton;
    public Button writingButton;
    public Text queueText;
    public Text transcriptionText;
    public string csvTranscriptionPath;
    private List<string> videoFiles;
    private List<string> videoQueue;
    private List<string> audioFiles;
    private List<string> audioQueue;
    private bool isPlaying;

    private string openAiApiKey = "OPENAI_API_KEY"; 
    private OpenAIApi openai = new OpenAIApi("OPENAI_API_KEY");

    public DropboxUploader uploader;
    void Start()
    {
        // // test for audio playing (mac bulit-in microphone)
        // audioSource.Play();

        // if (audioSource.isPlaying)
        // {
        //     Debug.Log("AudioSource is playing.");
        // }
        
        videoFiles = new List<string>();
        videoQueue = new List<string>();
        audioFiles = new List<string>();
        audioQueue = new List<string>();
        isPlaying = false;

        LoadVideoFiles();
        PopulateDropdown();
        queueButton.onClick.AddListener(QueueSelectedVideo);
        playButton.onClick.AddListener(PlayQueuedVideos);
        removeButton.onClick.AddListener(RemoveSelectedVideoFromQueue);
        backButton.onClick.AddListener(LoadTrackingScene);
        writingButton.onClick.AddListener(LoadwritingScene);
        videoPlayer.loopPointReached += OnVideoFinished;
        UpdateQueueText();

        writingButton.interactable = false;

        // Set the target AudioSource for the VideoPlayer
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        videoPlayer.SetTargetAudioSource(0, audioSource);

        csvTranscriptionPath = Path.Combine(Application.dataPath, "Resources/Audios/csvTranscription.csv");
    }

    void LoadVideoFiles()
    {
        string videopath = Path.Combine(Application.dataPath, "Resources/Videos");
        string audiopath = Path.Combine(Application.dataPath, "Resources/Audios");
        //string path = Application.dataPath + "/Resources/AudioRecordings/";
        Debug.Log(videopath);
        videoFiles.AddRange(Directory.GetFiles(videopath, "*.mp4"));
        audioFiles.AddRange(Directory.GetFiles(audiopath, "*.wav"));
        //Debug.Log(videoFiles);
    }

    void PopulateDropdown()
    {
        videoDropdown.options.Clear();
        foreach (string file in videoFiles)
        {
            string fileName = Path.GetFileNameWithoutExtension(file);
            videoDropdown.options.Add(new Dropdown.OptionData(fileName));
        }
    }

    void QueueSelectedVideo()
    {
        int selectedIndex = videoDropdown.value;
        if (selectedIndex >= 0 && selectedIndex < videoFiles.Count)
        {
            string selectedFile = videoFiles[selectedIndex];
            videoQueue.Add(selectedFile);
            
            Debug.Log(selectedFile + " added.");

            string selectedAudioFile = audioFiles[selectedIndex];
            audioQueue.Add(selectedAudioFile);
            UpdateQueueText();
        }
    }

    void PlayQueuedVideos()
    {
        if (!isPlaying && videoQueue.Count > 0)
        {
            PlayNextVideo();
        }
    }

    async void PlayNextVideo()
    {
        if (videoQueue.Count > 0)
        {
            string nextVideo = videoQueue[0];
            videoQueue.RemoveAt(0);
            videoPlayer.url = nextVideo;
            videoPlayer.Play();

            //string nextAudio = audioQueue[0];
            
            string nextAudio = Path.GetFileNameWithoutExtension(audioQueue[0]);
            playAudioClip = Resources.Load<AudioClip>("Audios/"+nextAudio);
            Debug.Log("playAudioClip: " + playAudioClip);
            //playAudioClip = Resources.Load<AudioClip>("/Resources/Audios/0.wav");

            if (playAudioClip == null)
            {
                Debug.LogError("Failed to load AudioClip: " + nextAudio);
                transcriptionText.text += "Audio file not found!\n";
            }
            else{
                audioSource.clip = playAudioClip;
                audioSource.Play();
                Debug.Log("Playing AudioClip: " + playAudioClip);

                //string currentMediaName = Path.GetFileNameWithoutExtension(audioQueue[0]); // e.g., "session_003"

                //OpenAI whisper transcription, get audio data, transcripe, and update translation text
                AudioClip trimmedClip = TrimSilence(playAudioClip, 0.01f);
                if (trimmedClip == null)
                {
                    transcriptionText.text += "Trimmed clip is empty or fully silent.\n";
                    return;
                }

                byte[] audioBytes = AudioClipToWav(trimmedClip);
                Debug.Log($"Uploading file of size: {audioBytes.Length} bytes");

                //approach 6 - trim silence, unitywebrequest based, manually prepare multipart form, bypass macos secure transport (in system config for curl)
                await SendWhisperRequest(
                    audioBytes,
                    nextAudio + "_trimmed.wav",
                    openAiApiKey,
                    "This is a narrated story by two children. Transcribe it clearly and correctly."
                );

            }

            isPlaying = true;
            audioQueue.RemoveAt(0);
            UpdateQueueText();
           
            
        }
        else{
            isPlaying = false;
            //writingButton.interactable = true; // move it to after getting all screenshots which can be slow, avoiding errors
            // parse the transcriptionText into individual sentences and save those in a text file
            SaveSentencesToCSV(transcriptionText.text);
            GenerateWritingPrompts(transcriptionText.text);
        }
    }

    public async Task SendWhisperRequest(byte[] audioBytes, string fileName, string ApiKey, string promptText)
    {
        if (audioBytes == null || audioBytes.Length < 44)
        {
            transcriptionText.text += "Invalid or empty audio data.\n";
            return;
        }

        string boundary = "----UnityFormBoundary" + DateTime.Now.Ticks.ToString("x");
        // Uses MemoryStream to build the multipart request body correctly; Avoids adding an invalid \r\n after binary audio data
        MemoryStream formStream = new MemoryStream();

        void WriteLine(string line)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\r\n");
            formStream.Write(bytes, 0, bytes.Length);
        }

        // -- file
        WriteLine("--" + boundary);
        WriteLine($"Content-Disposition: form-data; name=\"file\"; filename=\"{fileName}\"");
        WriteLine("Content-Type: audio/wav");
        WriteLine(""); // end of headers
        formStream.Write(audioBytes, 0, audioBytes.Length); // binary body, no newline

        // -- model
        WriteLine("\r\n--" + boundary);
        WriteLine("Content-Disposition: form-data; name=\"model\"");
        WriteLine("");
        WriteLine("whisper-1");

        // -- language
        WriteLine("--" + boundary);
        WriteLine("Content-Disposition: form-data; name=\"language\"");
        WriteLine("");
        WriteLine("en");

        // -- prompt
        WriteLine("--" + boundary);
        WriteLine("Content-Disposition: form-data; name=\"prompt\"");
        WriteLine("");
        WriteLine(promptText);

        // -- end
        WriteLine("--" + boundary + "--");

        byte[] bodyRaw = formStream.ToArray();

        

        UnityWebRequest request = new UnityWebRequest("https://api.openai.com/v1/audio/transcriptions", "POST");
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.chunkedTransfer = false;

        //force TLS 1.2 + Disable Keep-Alive  Multiple concurrent UnityWebRequests reusing the same TLS pipe (UnityTLS bug))
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        request.SetRequestHeader("Connection", "close");

        request.SetRequestHeader("Authorization", "Bearer " + ApiKey);
        request.SetRequestHeader("Content-Type", $"multipart/form-data; boundary={boundary}");
        request.SetRequestHeader("Content-Length", bodyRaw.Length.ToString());  // Manually set to avoid broken pipe

        var operation = request.SendWebRequest();
        while (!operation.isDone)
            await Task.Yield();

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Whisper request failed: " + request.error);
            Debug.LogError("Server response: " + request.downloadHandler.text);
            transcriptionText.text += "Transcription failed.\n";
        }
        else
        {
            string responseText = request.downloadHandler.text;
            Debug.Log("Whisper response: " + responseText);

            try
            {
                string transcription = ExtractWhisperTextFromJson(responseText);
                transcriptionText.text += transcription + "\n";
            }
            catch (Exception ex)
            {
                Debug.LogError("Failed to parse Whisper response: " + ex.Message);
                transcriptionText.text += "Failed to read transcription.\n";
            }
        }

        request.uploadHandler?.Dispose();
        request.downloadHandler?.Dispose();
        request.Dispose();
    }


    string ExtractWhisperTextFromJson(string json)
    {
        var match = Regex.Match(json, "\"text\"\\s*:\\s*\"(.*?)\"", RegexOptions.Singleline);
        if (match.Success)
        {
            return match.Groups[1].Value.Replace("\\n", "\n").Replace("\\\"", "\"");
        }
        else
        {
            throw new Exception("Could not find 'text' field in JSON.");
        }
    }


    void SaveSentencesToCSV(string transcription)
    {
        // Use regex to split text into sentences, keeping sentence-ending punctuation
        string pattern = @"(?<=[.!?])\s+|\n";  // Look for space(s) following a punctuation mark
        string[] sentences = Regex.Split(transcription, pattern);

        // Open the CSV file for writing
        using (StreamWriter writer = new StreamWriter(csvTranscriptionPath))
        {
            // Write a header to the CSV (optional)
            //writer.WriteLine("Sentence");

            // Write each sentence into the CSV file
            foreach (string sentence in sentences)
            {
                string trimmedSentence = sentence.Trim();  // Trim leading/trailing whitespace
                if (!string.IsNullOrEmpty(trimmedSentence))
                {
                    // Write the sentence to the CSV file
                    writer.WriteLine(trimmedSentence);
                }
            }
        }

        Debug.Log("Sentences saved to CSV at: " + csvTranscriptionPath);

        string dropboxPath = "/csvTranscription.csv";
        // Upload to Dropbox if uploader exists
        if (uploader != null)
            uploader.UploadCSV(csvTranscriptionPath, dropboxPath);
        else
            Debug.LogWarning("DropboxUploader is not assigned!");
    }

    async void GenerateWritingPrompts(string transcription)
    {
        string url = "https://api.openai.com/v1/chat/completions";
        // test for api connection
        // Application.OpenURL("https://api.openai.com/v1/chat/completions");

        // Build the chat prompt
        var messages = new List<Message>
        {
            new Message { role = "system", content = "You are a teacher helping children write better stories by analyzing their oral storytelling." },
            new Message {
                role = "user",
                content =
                "Analyze the following story, which was told by children. Extract one to five representative original sentences for each of the following story elements:\n" +
                "Setting, Rising action, Climax, Falling action, Resolution.\n" +
                "Then, generate one writing prompt for each part that helps children aged 8 to 14 to write down the story, try to use easy and direct words. Include some of the details from their original script for each writing prompt.\n" +
                "Prompt-Setting, Prompt-Rising action, Prompt-Climax, Prompt-Falling action, Prompt-Resolution.\n" +
                "Also, for each element, include an estimated timestamp in seconds (e.g., Time-Setting: 3.5) for when that part begins in the story.\n\n" +
                "Return the result in this format:\n" +
                "Setting: ...\nTime-Setting: ...\nPrompt-Setting: ...\nRising action: ...\nTime-Rising action: ...\nPrompt-Rising action: ...\n..." +
                "\n\nHere is the story transcription:\n" +
                $"\"{transcription}\""
            }
        };
                // "The purposes for each story element are: \n" +
                // "Setting: Introduce the situation and prepare the audience for what will happen; \n" +
                // "Rising action: Introduce the problem or challenge and describe the events leading up to the turning point or conflict; \n" +
                // "Climax: What is happening during the most exciting or important part of the story; \n" +
                // "Falling action: What happens after the climax and how the story moves toward a solution; \n" +
                // "Resolution: How the conflict is solved and the story comes to an end. \n" + 
                

        ChatRequest chatRequest = new ChatRequest
        {
            model = "gpt-4", // or "gpt-3.5-turbo"
            messages = messages,
            temperature = 0.7f,
            max_tokens = 500
        };

        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; // to enforce mordern tls - unity may default to 1.0/1.1

        string jsonRequest = JsonUtility.ToJson(chatRequest);

        UnityWebRequest request = new UnityWebRequest(url, "POST");
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonRequest);
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Authorization", "Bearer " + openAiApiKey);

        var operation = request.SendWebRequest();
        while (!operation.isDone) await Task.Yield(); // instead of task.yield() to avoid project freezing; request.sendwebrequest() does not support in unity 2022

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Error contacting OpenAI: " + request.error);
        }
        else
        {
            string json = request.downloadHandler.text;
            Debug.Log("Raw GPT Output: " + json);

            // Parse JSON manually (using JsonUtility is limited, so we'll do this very simply)
            ChatResponse chatResponse = JsonUtility.FromJson<ChatResponse>(json);
            string outputText = chatResponse.choices.First().message.content;

            Debug.Log("GPT Output:\n" + outputText);
            SaveWritingInstructionsCSV(outputText);
        }
    }

    //### extract writing elements and structure, needs openai sdk support for chat completion
    // async void GenerateWritingPrompts(string transcription)
    // {
    //     string prompt = 
    //         "Analyze the following story narrated by a child. " +
    //         "Extract and return the following elements in this format (each on its own line):\n\n" +
    //         "Setting: ...\n" +
    //         "Problem: ...\n" +
    //         "Turning Point: ...\n" +
    //         "Resolution: ...\n" +
    //         "Ending: ...\n" +
    //         "Characters: ...\n" +
    //         "Settings: ...\n" +
    //         "Events: ...\n" +
    //         "Prompt-Setting: A sentence prompt to help the child write the setting.\n" +
    //         "Prompt-Problem: A prompt to help the child write the problem.\n" +
    //         "Prompt-Turning Point: A prompt for the turning point.\n" +
    //         "Prompt-Resolution: A prompt for how the problem is solved.\n" +
    //         "Prompt-Ending: A prompt for how the story ends.\n\n" +
    //         "Here is the story:\n" + transcription;

    //     var completionRequest = new CreateCompletionRequest
    //     {
    //         Prompt = prompt,
    //         Model = "gpt-4",
    //         MaxTokens = 500,
    //         Temperature = 0.7
    //     };

    //     try
    //     {
    //         var response = await openai.CreateCompletion(completionRequest);
    //         string structuredOutput = response.Choices[0].Text.Trim();

    //         Debug.Log("Generated Writing Instructions:\n" + structuredOutput);

    //         SaveWritingInstructionsCSV(structuredOutput);
    //     }
    //     catch (Exception ex)
    //     {
    //         Debug.LogError("Error generating writing prompts: " + ex.Message);
    //     }
    // }

//### save extracted writing info into csv
    void SaveWritingInstructionsCSV(string structuredText)
    {
        string outputPath = Path.Combine(Application.dataPath, "Resources/Audios/writingInstructions.csv");

        // Example assumes OpenAI returns structured blocks. You would need to parse structuredText or format it into CSV string.
        var lines = new List<string>
        {
            "Section,Content"
        };

        //story-part timestamps, audio based
        var timestampMap = new Dictionary<string, float>();

        // Simple simulated parser — replace with proper parsing logic if needed
        string[] parts = structuredText.Split(new[] { "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in parts)
        {
            if (line.Contains(":"))
            {
                var split = line.Split(new[] { ':' }, 2);
                string section = split[0].Trim();
                string content = split[1].Trim();
                lines.Add($"{section},{content}");

                // Save timestamps
                if (section.StartsWith("Time-"))
                {
                    string key = section.Replace("Time-", "").Trim();
                    if (float.TryParse(content, out float timeInSec))
                    {
                        timestampMap[key] = timeInSec;
                    }
                }
            }  
        }

        File.WriteAllLines(outputPath, lines);
        Debug.Log("Writing instructions saved to CSV at: " + outputPath);

        // Proceed to capture video frames using those timestamps
        //StartCoroutine(CaptureScreenshotsFromVideo(timestampMap)); //can't load other scenes before the coroutine finishes

        // After saving instructions and extracting timestamps
        StartCoroutine(CaptureScreenshotsFromVideo(timestampMap, () =>
        {
            Debug.Log("All screenshots captured. Now entering writing scene...");
            writingButton.interactable = true; 
            
        }));

    }


    //###### trim silence in audio - doesn't work for now
    AudioClip TrimSilence(AudioClip clip, float threshold)
    {
        float[] samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);

        int start = 0;
        while (start < samples.Length && Mathf.Abs(samples[start]) < threshold) start++;

        int end = samples.Length - 1;
        while (end > start && Mathf.Abs(samples[end]) < threshold) end--;

        int newLength = end - start + 1;
        if (newLength <= 0) return null;

        float[] trimmedSamples = new float[newLength];
        System.Array.Copy(samples, start, trimmedSamples, 0, newLength);

        int sampleCount = newLength / clip.channels;
        AudioClip trimmedClip = AudioClip.Create("TrimmedClip", sampleCount, clip.channels, clip.frequency, false);
        trimmedClip.SetData(trimmedSamples, 0);
        return trimmedClip;
    }

//##### convert an AudioClip to a WAV byte[]
    public static byte[] AudioClipToWav(AudioClip clip)
    {
        MemoryStream stream = new MemoryStream();
        int sampleCount = clip.samples * clip.channels;
        float[] samples = new float[sampleCount];
        clip.GetData(samples, 0);

        // Convert to 16-bit PCM
        short[] intData = new short[samples.Length];
        byte[] bytesData = new byte[samples.Length * 2];

        for (int i = 0; i < samples.Length; i++)
        {
            intData[i] = (short)(samples[i] * short.MaxValue);
            byte[] byteArr = BitConverter.GetBytes(intData[i]);
            byteArr.CopyTo(bytesData, i * 2);
        }

        // WAV header
        int headerSize = 44;
        int fileSize = headerSize + bytesData.Length;

        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(fileSize - 8);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * 2);
            writer.Write((short)(clip.channels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(bytesData.Length);
            writer.Write(bytesData);
            return stream.ToArray();
        }

        // int sampleCount = clip.samples * clip.channels;
        // float[] samples = new float[sampleCount];
        // clip.GetData(samples, 0);

        // using (MemoryStream stream = new MemoryStream())
        // using (BinaryWriter writer = new BinaryWriter(stream))
        // {
        //     int hz = clip.frequency;
        //     short channels = (short)clip.channels;
        //     short bitsPerSample = 16;
        //     int byteRate = hz * channels * bitsPerSample / 8;
        //     int blockAlign = (short)(channels * bitsPerSample / 8);
        //     byte[] wavData = new byte[sampleCount * 2]; // 16-bit

        //     // Convert float samples to 16-bit PCM
        //     for (int i = 0; i < samples.Length; i++)
        //     {
        //         float sample = Mathf.Clamp(samples[i], -1f, 1f);
        //         short intSample = (short)(sample * short.MaxValue);
        //         byte[] byteArr = BitConverter.GetBytes(intSample);
        //         byteArr.CopyTo(wavData, i * 2);
        //     }

        //     // Write header
        //     writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        //     writer.Write(36 + wavData.Length); // File size - 8 bytes
        //     writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        //     writer.Write(Encoding.ASCII.GetBytes("fmt "));
        //     writer.Write(16); // PCM
        //     writer.Write((short)1); // Audio format = PCM
        //     writer.Write(channels);
        //     writer.Write(hz);
        //     writer.Write(byteRate);
        //     writer.Write(blockAlign);
        //     writer.Write(bitsPerSample);
        //     writer.Write(Encoding.ASCII.GetBytes("data"));
        //     writer.Write(wavData.Length);
        //     writer.Write(wavData);

        //     writer.Flush();
        //     return stream.ToArray();
        // }
    }

    //capture video frames based on auidio timstamps
    /***
    //VideoPlayer’s frame hasn't fully rendered to the RenderTexture before you're capturing it.
    IEnumerator CaptureScreenshotsFromVideo(Dictionary<string, float> timestampMap)
    {
        string[] keys = { "Introduction", "Problem", "Turning Point", "Resolution", "Ending" };

        string outputDir = Path.Combine(Application.dataPath, "Resources/WritingImages");
        if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

        foreach (string key in keys)
        {
            if (!timestampMap.ContainsKey(key)) continue;

            float timestamp = timestampMap[key];
            videoPlayer.time = timestamp;
            videoPlayer.Pause();

            // Wait for frame to be ready
            yield return new WaitForSeconds(0.1f);
            while (!videoPlayer.isPrepared) yield return null;

            RenderTexture rt = new RenderTexture(1920, 1080, 24);
            videoPlayer.targetTexture = rt;
            RenderTexture.active = rt;

            Texture2D screenshot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            screenshot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            screenshot.Apply();

            byte[] bytes = screenshot.EncodeToPNG();
            string filename = Path.Combine(outputDir, key.ToLower().Replace(" ", "") + ".png");
            File.WriteAllBytes(filename, bytes);

            Debug.Log("Screenshot saved: " + filename);

            // Cleanup
            videoPlayer.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
        }

        writingButton.interactable = true;

        Debug.Log("All key screenshots captured.");
    }

    // still getting black images 
    IEnumerator CaptureScreenshotsFromVideo(Dictionary<string, float> timestampMap)
    {
        string[] keys = { "Introduction", "Problem", "Turning Point", "Resolution", "Ending" };

        string outputDir = Path.Combine(Application.dataPath, "Resources/WritingImages");
        if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

        RenderTexture rt = new RenderTexture(1920, 1080, 24);
        Texture2D screenshot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

        videoPlayer.targetTexture = rt;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;

        foreach (string key in keys)
        {
            if (!timestampMap.ContainsKey(key)) continue;

            float timestamp = timestampMap[key];
            double fps = videoPlayer.frameRate > 1 ? videoPlayer.frameRate : 30.0;
            long targetFrame = (long)(timestamp * fps);

            videoPlayer.time = timestamp;
            videoPlayer.Play();

            // Wait until frame has updated
            yield return new WaitUntil(() => videoPlayer.frame >= targetFrame && videoPlayer.texture != null);
            
            // Extra delay to allow rendering to complete
            yield return new WaitForEndOfFrame();

            videoPlayer.Pause();
            RenderTexture.active = rt;

            screenshot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            screenshot.Apply();

            byte[] bytes = screenshot.EncodeToPNG();
            string filename = Path.Combine(outputDir, key.ToLower().Replace(" ", "") + ".png");
            File.WriteAllBytes(filename, bytes);

            Debug.Log($"Saved screenshot for {key} at timestamp {timestamp}s.");
        }

        videoPlayer.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();

        Debug.Log("All screenshots captured successfully.");
        writingButton.interactable = true;
    }

    ***/

    IEnumerator CaptureScreenshotsFromVideo(Dictionary<string, float> timestampMap, Action onComplete = null)
    {
        //string[] keys = { "Introduction", "Problem", "Turning Point", "Resolution", "Ending" };
        string[] keys = { "Setting", "Rising action", "Climax", "Falling action", "Resolution" };

        string outputDir = Path.Combine(Application.dataPath, "Resources/WritingImages");
        if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

        RenderTexture rt = new RenderTexture(1920, 1080, 24);
        videoPlayer.targetTexture = rt;

        Texture2D screenshot = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

        foreach (string key in keys)
        {
            if (!timestampMap.ContainsKey(key)) continue;

            float timestamp = timestampMap[key];
            videoPlayer.time = timestamp;
            videoPlayer.Play();

            // Wait for video to reach target frame
            yield return new WaitUntil(() => videoPlayer.frame > 0 && videoPlayer.texture != null);
            yield return new WaitForSeconds(0.1f); // allow frame to fully render

            videoPlayer.Pause();
            yield return new WaitForEndOfFrame();

            RenderTexture.active = rt;
            screenshot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            screenshot.Apply();

            string filename = Path.Combine(outputDir, key.ToLower().Replace(" ", "") + ".png");
            File.WriteAllBytes(filename, screenshot.EncodeToPNG());

            Debug.Log($"Screenshot saved: {filename}");
        }

        videoPlayer.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();

        onComplete?.Invoke(); // Callback when done
    }




    void OnVideoFinished(VideoPlayer vp)
    {
        Debug.Log("One clip finished.");
        PlayNextVideo();
    }

    void RemoveSelectedVideoFromQueue()
    {
        int selectedIndex = videoDropdown.value;
        if (selectedIndex >= 0 && selectedIndex < videoFiles.Count)
        {
            string selectedFile = videoFiles[selectedIndex];
            string selectedAudioFile = audioFiles[selectedIndex];
            if (videoQueue.Contains(selectedFile) && audioQueue.Contains(selectedAudioFile))
            {
                videoQueue.Remove(selectedFile);
                audioQueue.Remove(selectedAudioFile);
                Debug.Log(selectedFile + " removed.");
                UpdateQueueText();
            }
        }
    }

    void UpdateQueueText()
    {
        queueText.text = "All selected clips: ";
        foreach (string video in videoQueue)
        {
            Debug.Log(Path.GetFileNameWithoutExtension(video));
            queueText.text += Path.GetFileNameWithoutExtension(video) + "; ";
        }
    }

    void LoadTrackingScene()
    {
        SceneManager.LoadScene(1);
        // if back to the scene and record again, the video clip number will get overwrite starting from 0.
    }

    void LoadwritingScene()
    {
        SceneManager.LoadScene(6);
    }
}


//### add JSON helper classes to use unityWebRequest for calling openai chat api manually, current openai sdk doesn't support chat completion
[System.Serializable]
public class Message
{
    public string role;
    public string content;
}

[System.Serializable]
public class ChatRequest
{
    public string model;
    public List<Message> messages;
    public float temperature = 0.7f;
    public int max_tokens = 500;
}

[System.Serializable]
public class ChatChoice
{
    public int index;
    public Message message;
}

[System.Serializable]
public class ChatResponse
{
    public List<ChatChoice> choices;
}



// Explanation:
// UI Elements:

// queueButton: Button to add the selected video to the queue.
// playButton: Button to start playing the queued videos.
// removeButton: Button to remove the selected video from the queue.
// queueText: Text element to display the current queue of videos.
// Queue for Video Files:

// List<string> (videoQueue) manages the order of videos to be played. A List is used instead of a Queue to allow easy removal of items from any position.
// Loading Video Files:

// The LoadVideoFiles method loads all .mp4 files from the StreamingAssets/Recordings directory into the videoFiles list.
// Populating the Dropdown:

// The PopulateDropdown method clears the existing options in the dropdown and adds new options based on the file names of the videos.
// Queueing Selected Video:

// The QueueSelectedVideo method adds the selected video file to the videoQueue and updates the queue display.
// Playing Queued Videos:

// The PlayQueuedVideos method starts playing the next video in the queue if no video is currently playing and the queue is not empty.
// Playing Next Video:

// The PlayNextVideo method sets the url of the VideoPlayer to the next video in the queue, removes it from the queue, and starts playing it. It also updates the queue display.
// Handling Video Completion:

// The OnVideoFinished method is called when the video finishes playing and starts the next video in the queue by calling PlayNextVideo.
// Removing Selected Video from Queue:

// The RemoveSelectedVideoFromQueue method removes the selected video from the videoQueue and updates the queue display if it exists in the queue.
// Updating Queue Text:

// The UpdateQueueText method updates the queueText component to display the current queue of videos.