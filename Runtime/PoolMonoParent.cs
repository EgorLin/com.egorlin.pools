#if UNITY_6000_0_OR_NEWER
using UnityEngine;

namespace EgorLin.Pools
{
    public class PoolMonoParent
    {
        private static Transform poolRoot;
        private static RectTransform uiPoolRoot;

        public static Transform Root
        {
            get
            {
                if (poolRoot == null)
                {
                    var go = new GameObject("PoolRoot");
                    go.SetActive(false);
                    Object.DontDestroyOnLoad(go);
                    poolRoot = go.transform;
                }
                
                return poolRoot;
            }
        }

        public static RectTransform RootUI
        {
            get
            {
                if (uiPoolRoot == null)
                {
                    var canvasGo = new GameObject("PoolCanvas", typeof(RectTransform), typeof(Canvas));
                    Object.DontDestroyOnLoad(canvasGo);

                    var go = new GameObject("UIPoolRoot", typeof(RectTransform));
                    go.transform.SetParent(canvasGo.transform, false);
                    go.SetActive(false);

                    uiPoolRoot = go.GetComponent<RectTransform>();
                }
                
                return uiPoolRoot;
            }
        }
    }
}
#endif