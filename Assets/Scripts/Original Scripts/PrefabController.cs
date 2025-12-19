using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PrefabController : MonoBehaviour
{
    public Dictionary<string, List<float>> m_data_position = new Dictionary<string, List<float>>();
    public Dictionary<string, List<float>> m_data_rotation = new Dictionary<string, List<float>>();
    private Dictionary<string, List<float>>.KeyCollection m_ids;
    private GameObject loadedPrefab;
    private List<string> loadedID = new List<string>();
    private bool isLoaded = false;
    private GameObject controlPrefab;

    void Awake()
    {
        /*
        float[] test_position1 = {5.1f, 0f, 0f};
        float[] test_position2 = {-5.1f, 0f, 0f};
        m_data.Add("1", test_position1);
        m_data.Add("2", test_position2);
        */
        m_ids = m_data_position.Keys;
        LoadPrefab(m_ids);
    }

    //Instantiate all prefabs based on the IDs in the receiving message
    //Get ids & positions in received message: data[id] = position
    public void LoadPrefab(Dictionary<string, List<float>>.KeyCollection ids)
    {
        foreach(string id in ids)
        {
            if(id != null && id != "888")
            {
                loadedID.Add(id);
                Debug.Log("Get keys/ids from data dictionary" + id);
                loadedPrefab = Resources.Load<GameObject>($"Prefabs/{id}");
                //private PrefabStatus prefabScript = loadedPrefab.GetComponent<PrefabStatus>();
                if(loadedPrefab != null)
                {
                    GameObject.Instantiate(loadedPrefab, new Vector3(m_data_position[id][0],m_data_position[id][2], m_data_position[id][1]), Quaternion.Euler(m_data_rotation[id][1], m_data_rotation[id][0], m_data_rotation[id][2]));
                    //prefabScript.set_Loaded();
                    Debug.Log($"Game object with name {id} was loaded in " + m_data_position[id][0] + m_data_position[id][1] + m_data_position[id][2]);
                }
                else{
                    Debug.Log($"Unable to find a game object with name {id}");
                }
            }
            else{
                Debug.Log("No keys/ids from data dictionary");
            }
        }
    }

    // Update is called once per frame
    
    void Update()
    {
        m_ids = m_data_position.Keys;
        //change loaded prefabs' positions
        foreach(string id in m_ids)
        {
            if(id == null){
                Debug.Log("No keys/ids from data dictionary");
                break;
            }
            if(loadedID.Count < m_data_position.Count){
                LoadPrefab(m_ids);
            }
            isLoaded = false;
            foreach(string loaded_id in loadedID)
            {
                if(id.Equals(loaded_id) && id != "888")
                {
                    //loadedPrefab.transform.position = m_data[id];
                    controlPrefab = GameObject.Find(id+"(Clone)");
                    if(controlPrefab != null){
                        controlPrefab.transform.position = new Vector3(m_data_position[id][0],m_data_position[id][2], m_data_position[id][1]);
                        controlPrefab.transform.rotation = Quaternion.Euler(m_data_rotation[id][1], m_data_rotation[id][0], m_data_rotation[id][2]);
                        //Debug.Log($"Prefab {id} is moving!");
                        isLoaded = true;
                        break;
                    }
                    else{
                        Debug.Log($"Cannot find the game object with name {id} in the scene.");
                    }
                } 
                // destroy corresponding prefab(s) if the id(s) no longer exist(s). 
            } 
            if(isLoaded == false && id != "888")
            {
                loadedID.Add(id);
                loadedPrefab = Resources.Load<GameObject>($"Prefabs/{id}");
                loadedPrefab.transform.position = new Vector3(m_data_position[id][0],m_data_position[id][2], m_data_position[id][1]);
                loadedPrefab.transform.rotation = Quaternion.Euler(m_data_rotation[id][1], m_data_rotation[id][0], m_data_rotation[id][2]);
                Debug.Log($"New prefab with name {name} was loaded");
            }
        } 
    }
   
}
