using System.Collections.Generic;
using UnityEngine;
namespace SerProbe
{
    public class PlayerHolder : MonoBehaviour
    {
        public Opt<int> p_int;
        public Opt<string> p_string;
        public Opt<GameObject> p_go;
        public Opt<MySerializableStruct> p_struct;
        public Opt<int> p_none;
        public Res<int, string> p_res;
        public Opt<int>[] p_array;
        public List<Opt<string>> p_list;
        [SerializeReference] public IThing p_sr;
        [SerializeField] public Dictionary<int, string> p_dict;
        public PlayerSO p_so;
    }
}
