using System.Collections.Generic;
using UnityEngine;

namespace FakeNull
{
    // Serialized references. Setup (Editor/FakeNullEditor.cs) saves one of these in Main.unity and one in the
    // Resources/FakeNullHolder.prefab asset, with:
    //   unassigned*   never assigned
    //   missingGo/Mb  assigned to a sibling object (and its ProbeBehaviour) that was deleted before the last save
    //   missingSo     assigned to a ProbeSO asset that was deleted from the project after the save
    //   danglingGo    the YAML is patched to point at a local fileID that does not exist ("Missing" by construction)
    //   liveGo        assigned to a live object (control)
    //   goList/goArray = { live, deleted, never assigned }
    public class RefHolder : MonoBehaviour
    {
        public GameObject unassignedGo;
        [SerializeField] private Transform unassignedTf;
        public ProbeBehaviour unassignedMb;
        public ProbeSO unassignedSo;
        public GameObject missingGo;
        public ProbeBehaviour missingMb;
        public ProbeSO missingSo;
        public GameObject danglingGo;
        public GameObject liveGo;
        public List<GameObject> goList;
        public GameObject[] goArray;
        public Material materialTemplate;

        public Transform UnassignedTf { get => unassignedTf; set => unassignedTf = value; }
    }
}
