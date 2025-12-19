using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.IO;

public class DropboxUploader : MonoBehaviour
{
    //string accessToken = "";
    string accessToken = "sl.u.AGKN4GdWkm8R1Np12IfxMBDUh76RX_yKAkn_MkRs6iJZDmB_6gTeoJDtAYG2Ofqerm6zIidd5u5YSi0-kMMsFTRTHZkJkpufMiXqm-lLuoVLn1dmOKKbTT7RY4z73TIUeGyBoXioek1FtJuuxdinXoF_eP7oxQ3tdOypwRWBd1PFd_E4hJ9XHHwFO0osQyn6WW3kPesx_G6Qd8mFkoge6565_U0PHkoCSP5ptsBadpJB5EY60xijusaxpeShFWv2nAOdjsls_XualKgHreG2c_Eg-GQodz_Ln1UaZ_6YHH7Y8iFMjXrTjPy9pu8SSMNvDC7U58zJ9UBlT7QZx4ibv6BtI9dzZzUgx5F2ooOzvJCaWF4rnxrjPoLX3WkcX2dOISrJM0emjsQzL3iB2VspQN4zs6aXJ-WCTqSq5CFV7u3fS35ev3AI73A5G4Gdmq2HTbsnHmMi3IiRJ3zHjLd4zM6dqiwSOntl5M7h3X1v35Dq9oXlw1AFcrkPG77X7oldrUrsvQ3qbkK_2Z2aMcZkoFuEc9d_1mkGZ9x7mfNiV_Oj_0XEI4qwkk84b006QQMCwjx0vNtv-vKNgKVhLU3ULgQm04VZ1OIJfh7JtL-erXSnKBwrAHPB2srpdyiiNlPJFp8uToOsbOtSYgji3U3zcIAEukSP5Jqo1oIxMMuezwavwLeBqxZ6SPZEbyvwiOHQ8sVF2OeJYS-8gywtw5_FwbNYbRsmLivnUwoxeOlZ1H5bGAh0FKM_Dgjxj8Hyu_6eShuI96nXKSU53BQEffqA4DFNzlpjNi9vXBJP2dDV6sw5__TKUATlvl3j9NtQZT_3OBP3XUwYthN3RcffxIqky3dpOwz3xRnSDcFhG_KgS6f4eCLTTOFPbSyHgxEGhY1ULKIUn5l1pNDikgaKAOOo772RLrw0IKwKwfuGErhtEKheGsemXVUKP3sC05dr7KfZSoWW3Eltrmp4rvDMvGrFidI0vswMwyWwQfssjoPqmZ7lcPlCG0SXzgK1XDNAzaCuEqp5xVgURsi3JjlyoCzS0lQ1JYvMI9BZLTZjA98ukWSJVtjxTmvGFo5fbxE3wHArmW4Hhkz95Fkt_Xocpoc7alLiILuvfYQ2C8NHONUEKudN_BUf0iWmMqonhfJpyNTsZBj2xHcGx2PPU5Y7BnM9T5AC0bXVjTbT7zh_IvUAu5XXddv9WY9MzC9fMfOxEaoHJdmQIGp48QjW9xmLc5mXxtS4b-jvV7exRHXl8h_FbAGqN1li1f3ybr5Bhh6BG24UIw4mnWsT6o5sxnf_qldqC6Y0DkjzLCyYrqDj7zEPNV0XIHFzSag2Sdf6i2SXDZQTyWr2G0z_mbadV-86jD-aup7FDADN3grVpChHFSVAhRCmQBjR2304vSZecTphZrx5K9WjcC6iWbGgu4ndGNkJhRc3";

    public void UploadCSV(string localPath, string dropboxPath)
    {
        Debug.Log("UploadCSV called");
        StartCoroutine(Upload(localPath, dropboxPath));
        Debug.Log("Coroutine started");
    }

    IEnumerator Upload(string localPath, string dropboxPath)
    {
        if (!File.Exists(localPath))
        {
            Debug.LogError("CSV file does not exist at: " + localPath);
            yield break;
        }

        byte[] fileData = System.IO.File.ReadAllBytes(localPath);
        UnityWebRequest www = UnityWebRequest.Put("https://content.dropboxapi.com/2/files/upload", fileData);
        www.method = UnityWebRequest.kHttpVerbPOST;
        www.SetRequestHeader("Authorization", "Bearer " + accessToken);
        //www.SetRequestHeader("Dropbox-API-Arg", "{\"path\": \"/" + dropboxPath + "\",\"mode\": \"overwrite\"}");
        www.SetRequestHeader("Dropbox-API-Arg", "{\"path\": \"" + dropboxPath + "\",\"mode\": \"overwrite\",\"autorename\": false,\"mute\": false}");

        www.SetRequestHeader("Content-Type", "application/octet-stream");

        Debug.Log("Before SendWebRequest");
        yield return www.SendWebRequest();
        Debug.Log("After SendWebRequest");

        if (www.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Upload to dropbox failed: " + www.error);
            Debug.LogError("Server response: " + www.downloadHandler.text);
        }
        else    
            Debug.Log("Upload to dropbox successful!"); 
    }
}