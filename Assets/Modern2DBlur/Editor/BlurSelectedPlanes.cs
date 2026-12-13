using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal sealed class BlurSelectedPlanes : EditorWindow
    {
        [Serializable] sealed class Row { public SpriteRenderer sprite; public bool custom; public float radius; }
        [SerializeField] List<Row> rows = new List<Row>();
        [SerializeField] float far=10, near=1;
        bool details, orderConfirmed;
        string notice;
        Vector2 scroll;
        
        internal static void Open()
        {
            var w=GetWindow<BlurSelectedPlanes>("Blur Selected Planes");
            w.minSize=new Vector2(390,280);w.ReadSelection();w.Show();
        }
        static int Compare(SpriteRenderer a,SpriteRenderer b)
        {
            int key=SortingLayer.GetLayerValueFromID(a.sortingLayerID).CompareTo(SortingLayer.GetLayerValueFromID(b.sortingLayerID));
            return key!=0?key:a.sortingOrder.CompareTo(b.sortingOrder);
        }
        internal static float RadiusAt(int index,int count,float far,float near) =>
            Mathf.Round(4*Mathf.Lerp(far,near,count<2?0:(float)index/(count-1)))*.25f;
        void ReadSelection()
        {
            rows.Clear();notice=null;orderConfirmed=false;
            foreach(var obj in Selection.gameObjects)
            {
                if(!obj.TryGetComponent(out SpriteRenderer s) || !Editable(s))
                {rows.Clear();notice="Select only editable scenery sprites from the current stage.";return;}
                rows.Add(new Row{sprite=s});
            }
            rows.Sort((a,b)=>{int c=Compare(a.sprite,b.sprite);return c!=0?c:a.sprite.GetInstanceID().CompareTo(b.sprite.GetInstanceID());});
            if(rows.Count<2){notice="Select at least two scenery planes in the Hierarchy, then use Read selection.";return;}
            var scene = rows[0].sprite.gameObject.scene;
            if (rows.Exists(row => row.sprite.gameObject.scene != scene))
                notice = "Select scenery from one scene, then click Read selection.";
        }

        readonly HashSet<long> seenOrders = new HashSet<long>();

        bool NeedsOrderReview()
        {
            seenOrders.Clear();
            var group = rows[0].sprite.GetComponentInParent<SortingGroup>();
            for (int i = 0; i < rows.Count; i++)
            {
                var renderer = rows[i].sprite;
                long key = ((long)renderer.sortingLayerID << 32) | (uint)renderer.sortingOrder;
                if (!seenOrders.Add(key) || renderer.GetComponentInParent<SortingGroup>() != group) return true;
            }
            return false;
        }
        static bool Editable(SpriteRenderer r)=> r && r.sprite && r.gameObject.scene.IsValid() && r.gameObject.scene.isLoaded &&
            !EditorUtility.IsPersistent(r) && (r.gameObject.hideFlags & HideFlags.NotEditable)==0 &&
            StageUtility.GetStageHandle(r.gameObject).Equals(StageUtility.GetCurrentStageHandle());
        void OnGUI()
        {
            BlurEditorUI.Header("Blur Selected Planes","Far to near. Only the sprites listed below are changed.");
            using(var h=new EditorGUILayout.HorizontalScope()) {GUILayout.Label($"{rows.Count} selected planes",EditorStyles.boldLabel);if(GUILayout.Button("Read selection",GUILayout.Width(110))) ReadSelection();}
            far=EditorGUILayout.Slider("Far blur (source px)",far,0,32);
            near=Mathf.Min(near,far);
            details=EditorGUILayout.Foldout(details,"Near radius and individual overrides",true);
            if(details)near=EditorGUILayout.Slider("Near blur",near,0,far);
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.Info);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            bool valid=rows.Count>=2;
            for(int i=0;i<rows.Count;i++)
            {
                var r=rows[i];var s=r.sprite;
                valid &= Editable(s) && rows[0].sprite && s && s.gameObject.scene==rows[0].sprite.gameObject.scene;
                using(var h=new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label((i+1).ToString(),GUILayout.Width(20));
                    GUILayout.Label(s?s.name:"Missing",EditorStyles.boldLabel);
                    GUILayout.Label(s?$"{s.sortingLayerName} / {s.sortingOrder}":"—",EditorStyles.miniLabel,GUILayout.Width(95));
                    GUILayout.Label($"{(r.custom?r.radius:RadiusAt(i,rows.Count,far,near)):0.##} px",GUILayout.Width(50));
                    using(new EditorGUI.DisabledScope(i==0))if(GUILayout.Button("↑",GUILayout.Width(25))){Swap(i,i-1);GUIUtility.ExitGUI();}
                    using(new EditorGUI.DisabledScope(i==rows.Count-1))if(GUILayout.Button("↓",GUILayout.Width(25))){Swap(i,i+1);GUIUtility.ExitGUI();}
                }
                if(details){bool next=EditorGUILayout.ToggleLeft("Override radius",r.custom);if(next&&!r.custom)r.radius=RadiusAt(i,rows.Count,far,near);r.custom=next;if(next)r.radius=EditorGUILayout.Slider("Source pixels",r.radius,0,32);}
            }
            EditorGUILayout.EndScrollView();
            if (valid && NeedsOrderReview())
            {
                EditorGUILayout.HelpBox("These planes have tied orders or different Sorting Groups. Use the arrows to put the farthest plane first.", MessageType.Info);
                orderConfirmed = EditorGUILayout.ToggleLeft("Use this far-to-near order", orderConfirmed);
                valid &= orderConfirmed;
            }
            EditorGUILayout.HelpBox("New components use Gaussian. Existing lens settings stay intact. Apply enables the listed sprite blurs; cameras and sorting orders are untouched.",MessageType.None);
            using(new EditorGUI.DisabledScope(!valid || EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("Apply to listed sprites",GUILayout.Height(26)))
                {
                    Undo.IncrementCurrentGroup();int g=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Blur selected planes");
                    for(int i=0;i<rows.Count;i++)ApplyRadius(rows[i].sprite,rows[i].custom?rows[i].radius:RadiusAt(i,rows.Count,far,near));
                    Undo.CollapseUndoOperations(g);BlurEditorUI.RepaintViews();ShowNotification(new GUIContent("Plane radii applied"));
                }
        }
        void Swap(int a,int b){var item=rows[a];rows[a]=rows[b];rows[b]=item;orderConfirmed=false;Repaint();}
        internal static void ApplyRadius(SpriteRenderer s,float r)
        {
            var fx=s.GetComponent<ModernBlurSprite>();
            if(!fx){fx=Undo.AddComponent<ModernBlurSprite>(s.gameObject);}
            Undo.RecordObject(fx,"Set plane blur radius");fx.radius=Mathf.Clamp(r,0,32);fx.enabled=true;BlurSetup.Mark(fx);
        }
    }
}
