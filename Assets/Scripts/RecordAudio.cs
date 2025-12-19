using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class RecordAudio : MonoBehaviour
{
    AudioClip myAudioClip;
    string current_audio_file = null;
    public AudioClip playAudioClip;
    AudioSource audioSource;

    public long stopTimestamp;
    public long startTimestamp;

    int fileCount;
    string filePath;

    public bool isReplay = false;

    void Start() { 
        filePath = Application.dataPath + "/Resources/AudioRecordings";

        myAudioClip = Microphone.Start(null, true, 300, 44100);
        startTimestamp = new DateTimeOffset(DateTime.UtcNow).ToUnixTimeMilliseconds();
        Debug.Log("startTimestamp:"+startTimestamp);
        GameObject.Find("Global Control").GetComponent<GlobalControl>().startTime = startTimestamp;

        Debug.Log("Microphone detected: "+ Microphone.devices[0]);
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


    public void StopRecord_Save()
    {
        fileCount = GetFilesCount(filePath) + 1;
        current_audio_file = "Audio_"+fileCount;
        SavWav.Save(current_audio_file, myAudioClip);
        stopTimestamp = new DateTimeOffset(DateTime.UtcNow).ToUnixTimeMilliseconds();
        Debug.Log("stopTimestamp:"+stopTimestamp);
        GameObject.Find("Global Control").GetComponent<GlobalControl>().endTime = stopTimestamp;
        
        isReplay = true;
        SceneManager.LoadScene(0);
    }

    public void ReplayAudio()
    {
        //Read movents between (starttim,endtime)
        //start movements
        playAudioClip = Resources.Load<AudioClip>("Recordings/Audio_"+fileCount);
        audioSource = GameObject.Find("Recording Audio").GetComponent<AudioSource>();
        audioSource.PlayOneShot(playAudioClip);
        //audio.Play(); put play function here
        // Save timestamp to file with audio  ex - filename, starttinme, endtime
    }

/*
    void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 60, 50), "Record"))
        {
            
        }
        if (GUI.Button(new Rect(10, 70, 60, 50), "Save"))  //stop and save
        {
            
        }
        if (GUI.Button(new Rect(10, 120, 60, 50), "Play"))
        {
            
        }


    }
*/
}