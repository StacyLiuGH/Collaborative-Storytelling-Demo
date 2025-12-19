using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;
using System.Linq;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class Replay : MonoBehaviour
{
    public AudioClip replayAudioClip;
    AudioSource replayAudioSource;
    public GameObject block;

    private Dictionary<int, ArrayList> csv_data = new Dictionary<int, ArrayList>();
    private List<int> count_list = new List<int>();

    //private Dictionary<string, float[]> _values = new Dictionary<string, float[]>();
    private Dictionary<string, GameObject> Figurines = new Dictionary<string, GameObject>();
    
    int Update_Count_Fig = 0;
//    Dictionary<long, ArrayList> data = new Dictionary<>();

    float dis_postion = 0f;
    float dis_rotation = 0f;
    private float camera_height;
    private float camera_pitch;
    private Vector3 pre_camera_position;
    private Vector3 pre_camera_rotation;
    private float speed = 1500.0f;
    private string CamID = "0";

    private long startTime;
    private long endTime;

    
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

    public void ExitToMainGUI()
    {
        SceneManager.LoadScene(0);
    }

    public static List<int> CovertKeysToList(Dictionary<int, ArrayList> dict)
    {
        List<int> result = new List<int>();
        foreach (var k in dict.Keys)
        {
            result.Add(k);
        }
        return result;
    }

    void Start()
    {
        //read in CSV
        /*
        Update_Count_Fig = 0;
        var dataset = Resources.Load<TextAsset>("CSV/"+fileName_csv);
        var dataLines = dataset.text.Split('\n'); 
        */
        //get audio timestamps
        startTime = GameObject.Find("Global Control").GetComponent<GlobalControl>().startTime;
        endTime = GameObject.Find("Global Control").GetComponent<GlobalControl>().endTime;

        string filePath_csv = Application.dataPath + "/Resources/CSV";
        csv_data = Get_Data(filePath_csv, (long)endTime, (long)startTime);
        //test for csv_2, audio_2
        //csv_data = Get_Data(filePath_csv, (long)1660934989911.0, (long)1660934839394.0);
        count_list = CovertKeysToList(csv_data);

        //int value = 9;

    	//calculate the number of files in the folder, get the latest file name
    	string filePath_wav = Application.dataPath + "/Resources/Recordings";
    	int fileCount_wav = GetFilesCount(filePath_wav);

    	//replay audio
    	replayAudioClip = Resources.Load<AudioClip>("Recordings/"+"Audio_"+fileCount_wav);
    	replayAudioSource = GameObject.Find("Replaying Audio").GetComponent<AudioSource>();
        replayAudioSource.PlayOneShot(replayAudioClip);
    	
    }

    public Dictionary<int, ArrayList> Get_Data(string path, long end_time, long start_time)
    {   
        int fCount = Directory.GetFiles(path, "*.csv", System.IO.SearchOption.AllDirectories).Length;
        string temp_path = "Server_" + fCount.ToString() + ".csv";
        string myUri = path + "/" + temp_path;
        Debug.Log(myUri);
        ArrayList overallresults = new ArrayList();

        //check for the timestamp range (second), if matches first 10 digits after split, get the first csv timestamp

        string[] lines = System.IO.File.ReadAllLines(myUri);
        foreach (string line in lines)
        {
            string[] columns = line.Split(',');
            string tmp_v = columns[0];
            double timestamp = double.Parse(tmp_v);
            if (timestamp > end_time)
            {
                break;
            }
            if (timestamp >= start_time)
            {
                overallresults.Add(columns);
            }
        }

        Dictionary<int, ArrayList> newdata = new Dictionary<int, ArrayList>();
        int count = 0;    //?
        double current_time = (double)start_time;
        while (overallresults.Count > 0)
        {
            string[] row_v = (string[])overallresults[0];
            string tmp_key = row_v[1];
            double tmp_time = double.Parse(row_v[0]);

            double tmp_current_time = current_time + (count * 17);
            if (tmp_time <= tmp_current_time+17 && tmp_time >= tmp_current_time)
            {
                if(!newdata.ContainsKey(count))
                {
                    newdata.Add(count,new ArrayList());
                }
                newdata[count].Add(row_v);
                Debug.Log(count+":"+row_v[0]+"," +row_v[1]+","+row_v[2]+","+row_v[3]+","+row_v[4]+","+row_v[5]+","+row_v[6]+","+row_v[7]);
                overallresults.RemoveAt(0);
            }
            else
            {
                count += 1;
            }
        }
        return newdata;
    }

    public Dictionary<string, float[]> getFigValues(ArrayList data)
    {
        Dictionary<string, float[]> result = new Dictionary<string, float[]>();

        for (int i=0; i<data.Count; i++)
        {
            string[] _values = (string[])data[i];
            string id = _values[1].Split('.')[0];
            //Debug.Log(id+": "+ float.Parse(_values[2]));

            float[] location;
            location = new float[6] {float.Parse(_values[2]), float.Parse(_values[3]), float.Parse(_values[4]), 
                                            float.Parse(_values[5]), float.Parse(_values[6]), float.Parse(_values[7])};
            result.Add(id, location);
        }
        return result;
    }

    // Update is called once per frame
    void Update()
    {
        Camera Cam = gameObject.GetComponent<Camera>();
        if (Update_Count_Fig <= csv_data.Keys.Last())
        {
            if (csv_data.ContainsKey(Update_Count_Fig))
            {
                if (csv_data[Update_Count_Fig]!=null)
                {
                    //Debug.Log(csv_data[count_list[Update_Count_Fig]][0]);

                    //Dictionary<string, float[]> _values = getFigValues(csv_data[count_list[Update_Count_Fig]]);
                    Dictionary<string, float[]> _values = getFigValues(csv_data[Update_Count_Fig]);
                    List<string> keyList = new List<string>(_values.Keys);
                    List<string> FigKeyList = new List<string>(Figurines.Keys);

                    foreach (string Object in FigKeyList)
                    {
                        if (!keyList.Contains(Object))
                        {   
                            Destroy(Figurines[Object]);
                            Figurines.Remove(Object);
                        }
                    }

                    if (!keyList.Contains(CamID))
                    {
                        camera_height = camera_pitch = 0f;
                        // lerp
                        Cam.transform.position = Vector3.MoveTowards(Cam.transform.position, new Vector3(0f, 8.0f, 49.0f), speed * Time.deltaTime);
                        Cam.transform.rotation = Quaternion.RotateTowards(Cam.transform.rotation, Quaternion.Euler(0, -180, 0), speed * Time.deltaTime);
                        Debug.Log("Back ro the main camera!");
                    }

                    foreach (string Object in keyList)
                    {
                        var PX = -(float)_values[Object][0];
                        var PY = (float)_values[Object][1];
                        var PZ = (float)_values[Object][2];

                        var RX = (float)_values[Object][3];
                        var RY = -(float)_values[Object][4];
                        var RZ = (float)_values[Object][5];

                        Vector3 axis = new Vector3(-RX, RY, -RZ);

            
                        if (Object == CamID)
                        {
                            camera_height = 0f;
                            camera_pitch = 0f;

                            if (pre_camera_position!=null)
                            {
                                dis_postion = Vector3.Distance(pre_camera_position, new Vector3(PX, PY+camera_height, PZ));
                                Debug.Log("dis_postion:"+dis_postion);
                            }
                            if ((pre_camera_position==null) || (dis_postion>0.2f))
                            {
                                Cam.transform.position = Vector3.MoveTowards(Cam.transform.position, new Vector3(PX, PY+camera_height+13f, PZ-3f), speed * Time.deltaTime);
                                pre_camera_position = new Vector3(PX, PY+camera_height+13f, PZ);
                            }

                            if (pre_camera_rotation!=null)
                            {
                                dis_rotation = Vector3.Distance(pre_camera_rotation, new Vector3(RX-camera_pitch, RY, RZ));
                                Debug.Log("dis_rotation:"+dis_rotation);
                            }
                            if ((pre_camera_rotation==null) || (dis_rotation>5f))
                            {
                                Cam.transform.rotation = Quaternion.Slerp(Cam.transform.rotation, Quaternion.Euler(RX-camera_pitch, RY, RZ), speed * Time.deltaTime);
                                pre_camera_rotation = new Vector3(RX-camera_pitch, RY, RZ);
                            }
                
                        }
                        else
                        {
                            if (Figurines.ContainsKey(Object))
                            {
                                Figurines[Object].transform.position = Vector3.MoveTowards(Figurines[Object].transform.position, new Vector3(PX, PY+13f, PZ), 50f * Time.deltaTime);
                                Figurines[Object].transform.rotation = Quaternion.Slerp(Figurines[Object].transform.rotation, Quaternion.Euler(RX-90, RY, RZ), 50f * Time.deltaTime);
                            }
                            else
                            {
                                Debug.Log(Object);
                                block = Resources.Load<GameObject>($"Prefabs/{Object}");
                                GameObject Fig = GameObject.Instantiate(block, new Vector3(PX, PY+13f, PZ), Quaternion.Euler(RX-90, RY, RZ));
                                Figurines.Add(Object, Fig);
                            }    
                        }
                    }
                }

            }

        }
        else
        {
            enabled = false;
        }

        Update_Count_Fig += 1;
    		
    }
}

