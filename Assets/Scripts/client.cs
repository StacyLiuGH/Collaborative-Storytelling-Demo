using System.Collections.Concurrent;
using System.Threading;
using NetMQ;
using UnityEngine;
using NetMQ.Sockets;

using System;
using System.Collections.Generic;
using NetMQ.Sockets;
using Newtonsoft.Json.Linq;

using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class NetMqListener
{
    private readonly Thread _listenerWorker;

    private bool _listenerCancelled;

    public delegate void MessageDelegate(string message);

    private readonly MessageDelegate _messageDelegate;

    private readonly ConcurrentQueue<string> _messageQueue = new ConcurrentQueue<string>();

    private void ListenerWork()
    {
        AsyncIO.ForceDotNet.Force();
        using (var subSocket = new SubscriberSocket())
        {
            subSocket.Connect("tcp://127.0.0.1:5000");
            subSocket.Subscribe("");
            while (!_listenerCancelled)
            {
                string frameString;
                if (!subSocket.TryReceiveFrameString(out frameString)) continue;
                Debug.Log(frameString);
                _messageQueue.Enqueue(frameString);
            }
            subSocket.Close();
        }
        NetMQConfig.Cleanup();
    }

    public void Update()
    {
        while (!_messageQueue.IsEmpty)
        {
            string message;
            if (_messageQueue.TryDequeue(out message))
            {
                _messageDelegate(message);
            }
            else
            {
                break;
            }
        }
    }

    public NetMqListener(MessageDelegate messageDelegate)
    {
        _messageDelegate = messageDelegate;
        _listenerWorker = new Thread(ListenerWork);
    }

    public void Start()
    {
        _listenerCancelled = false;
        _listenerWorker.Start();
    }

    public void Stop()
    {
        _listenerCancelled = true;
        _listenerWorker.Join();
    }
}

public class client : MonoBehaviour
{
    private NetMqListener _netMqListener;
    public GameObject block;
    public GameObject cameraControlPanel;
    public Slider heightSlider;
    public Slider pitchSlider;
    private float camera_height;
    private float camera_pitch;
    private Vector3 pre_camera_position;
    private Vector3 pre_camera_rotation;
    
    private float speed = 500.0f;
    private string CamID = "0";
    private float camera_Y_offset = 5.0f;
    private float camera_Z_offset = 2.0f;
    private  float ground_offset = 1f;

    //private string[] GroundIDs ={"5","6","7","8"};

    private Dictionary<string, GameObject> Figurines = new Dictionary<string, GameObject>();
    
    [SerializeField]
    private Text heightTextValue;
    [SerializeField]
    private Text pitchTextValue;

    private void HandleMessage(string message)
    {
		var splittedStrings = message.Split(' ');
		Dictionary<string, float[]> _values = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, float[]>>(message);
		List<string> keyList = new List<string>(_values.Keys);
		List<string> FigKeyList = new List<string>(Figurines.Keys);
        Camera Cam = gameObject.GetComponent<Camera>();
        float dis_postion = 0f;
        float dis_rotation = 0f;

        bool _hasFirstTrackedApply = false;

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
            cameraControlPanel.gameObject.SetActive(false);
            camera_height = camera_pitch = 0f;
            heightSlider.value = pitchSlider.value = 0;
            // lerp
            //Cam.transform.position = Vector3.MoveTowards(Cam.transform.position, new Vector3(0f, 8.0f, 49.0f), speed * Time.deltaTime);
            //Cam.transform.rotation = Quaternion.RotateTowards(Cam.transform.rotation, Quaternion.Euler(0, -180, 0), speed * Time.deltaTime);
            
            // immediate change
            Cam.fieldOfView = 60f;
            Cam.transform.position = new Vector3(0f, 8.0f, 49.0f);
            Cam.transform.rotation = Quaternion.Euler(0, -180, 0);

            _hasFirstTrackedApply = false; // reset so next detection snaps correctly

            Debug.Log("Back to the main camera!");
        }

		foreach (string Object in keyList)
		{
			var PX = -(float)_values[Object][0];
			var PY = (float)_values[Object][1]+ground_offset;
			var PZ = (float)_values[Object][2];

			var RX = (float)_values[Object][3];
			var RY = -(float)_values[Object][4];
			var RZ = (float)_values[Object][5];

            Debug.Log("PY:"+PY);

            //float theta = (float)_values[Object][6];

            //float theta = (float)(Math.Sqrt(RX*RX + RY*RY + RZ*RZ)*180/Math.PI);
            Vector3 axis = new Vector3(-RX, RY, -RZ);
            //Quaternion rot = Quaternion.AngleAxis(theta, axis);
            //Debug.Log(rot);

            
            if (Object == CamID)
            {
                cameraControlPanel.SetActive(true);
                camera_height = heightSlider.value;
                camera_pitch = pitchSlider.value;
                //heightTextValue.text = camera_height.ToString();
                //pitchTextValue.text = camera_pitch.ToString();

                Cam.fieldOfView = 70f;

                // Intended rotation from ArUco (keep your sign flips that already work)
                Quaternion targetRot = Quaternion.Euler(RX - camera_pitch, RY, RZ);

                //Vector3 offset = -Cam.transform.forward * camera_Z_offset + Cam.transform.up * camera_Y_offset; //the first-frame X/Z mismatch caused by using Cam.transform.forward/up
                //Vector3 targetPos = new Vector3(PX, PY+camera_height, PZ) + offset;

                // Offset in target space
                Vector3 localOffset = (-Vector3.forward * camera_Z_offset) + (Vector3.up * camera_Y_offset);
                Vector3 worldOffset = targetRot * localOffset;
                Vector3 targetPos = new Vector3(PX, PY+camera_height, PZ) + worldOffset;

                //Vector3 targetPos = new Vector3(PX, PY+camera_height, PZ) + new Vector3 (0, camera_Y_offset, camera_Z_offset);
                
                //make sure the first frame snaps correctly, otherwise the targetpos was computed relative to the default camera position instead of the real-time camera pos
                if (!_hasFirstTrackedApply)
                {
                    Cam.transform.SetPositionAndRotation(targetPos, targetRot); // snap first time
                    pre_camera_position = targetPos;
                    pre_camera_rotation = new Vector3(RX-camera_pitch, RY, RZ);
                    _hasFirstTrackedApply = true;
                }
                else
                {
                    //record previous camera postion/rotation & add a threshold here
                    dis_postion = Vector3.Distance(pre_camera_position, targetPos);
                    //dis_postion = Vector3.Distance(pre_camera_position, new Vector3(PX, PY+camera_height+camera_Y_offset, PZ+camera_Z_offset));
                    Debug.Log("dis_postion:"+dis_postion);
                    if (dis_postion>0.5f)
                    {
                        //targetPos = new Vector3(PX, PY, PZ) + offset;
                        Cam.transform.position = Vector3.MoveTowards(Cam.transform.position, targetPos, speed * Time.deltaTime);
                        pre_camera_position = targetPos;

                        //Cam.transform.position = Vector3.MoveTowards(Cam.transform.position, new Vector3(PX, PY+camera_height+camera_Y_offset, PZ+camera_Z_offset), speed * Time.deltaTime);
                        //pre_camera_position = new Vector3(PX, PY+camera_height+camera_Y_offset, PZ+camera_Z_offset);
                    }

                    dis_rotation = Vector3.Distance(pre_camera_rotation, new Vector3(RX-camera_pitch, RY, RZ));
                    Debug.Log("dis_rotation:"+dis_rotation);
                    if (dis_rotation>5f)
                    {
                        Cam.transform.rotation = Quaternion.Slerp(Cam.transform.rotation, Quaternion.Euler(RX-camera_pitch, RY, RZ), speed * Time.deltaTime);
                        pre_camera_rotation = new Vector3(RX-camera_pitch, RY, RZ);
                    }
                }
            }
            //else if(!Array.Exists(GroundIDs, element => element == Object))
            else
            {
                if (Figurines.ContainsKey(Object))
                {
                    if (Object == "10")
                    {
                        PY = PY+2f;
                    }
                    Figurines[Object].transform.position = Vector3.MoveTowards(Figurines[Object].transform.position, new Vector3(PX, PY, PZ), speed * Time.deltaTime);
                    Figurines[Object].transform.rotation = Quaternion.Slerp(Figurines[Object].transform.rotation, Quaternion.Euler(RX-90, RY, RZ), speed * Time.deltaTime); 
                }
                else
                {
                    Debug.Log(Object);
                    block = Resources.Load<GameObject>($"Prefabs/{Object}");
                    //GameObject Fig = GameObject.Instantiate(block, new Vector3(PX, PY, PZ), Quaternion.AngleAxis (theta, axis));
                    //GameObject Fig = GameObject.Instantiate(block, new Vector3(PX, PY, PZ), Quaternion.Euler(RX-90, RY, RZ));
                    if (Object == "10")
                    {
                        PY = PY+2f;
                    }
                    GameObject Fig = GameObject.Instantiate(block, new Vector3(PX, PY, PZ), Quaternion.Euler(RX-90, RY, RZ));
                    Figurines.Add(Object, Fig);
                }    
            }
		}
    }

 
    private void Start()
    {
        _netMqListener = new NetMqListener(HandleMessage);
        _netMqListener.Start();
        cameraControlPanel.gameObject.SetActive(false);
        camera_height = 0f;
        camera_pitch = 0f;
    }

    private void Update()
    {
        _netMqListener.Update();
    }

    private void OnDestroy()
    {
        _netMqListener.Stop();
    }
}
