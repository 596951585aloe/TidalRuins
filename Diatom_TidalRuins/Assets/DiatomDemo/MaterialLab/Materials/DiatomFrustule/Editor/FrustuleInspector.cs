using UnityEditor;
using UnityEngine;
using System.IO;

namespace Diatom.MaterialLab.Editor
{
    public sealed class FrustuleInspector : ShaderGUI
    {
        bool expanded;
        Texture current;
        ValveRecipe recipe;
        public override void OnGUI(MaterialEditor editor,MaterialProperty[] properties)
        {
            editor.PropertiesDefaultGUI(properties);
            if(editor.targets.Length!=1)return;
            var mat=(Material)editor.target;
            EditorGUILayout.Space();
            expanded=EditorGUILayout.Foldout(expanded,"Bake Structure  /  烘焙壳纹",true);
            if(!expanded)return;
            var map=mat.GetTexture("_Structure");
            if(recipe==null || current!=map)
            {
                current=map;
                recipe=FrustuleBaker.Read(map)??ValveRecipe.Default(ValveForm.Naviculoid);
            }
            var s=recipe;
            var form=(ValveForm)EditorGUILayout.EnumPopup("结构类型",s.form);
            if(form!=s.form)recipe=s=ValveRecipe.Default(form);
            bool radial=form==ValveForm.CentricRadiate;
            s.ribs=EditorGUILayout.IntSlider(radial?"放射肋数":"横纹数量",s.ribs,8,112);
            s.rows=EditorGUILayout.IntSlider(radial?"环带数量":"每侧孔列",s.rows,4,36);
            s.aperture=EditorGUILayout.Slider("孔径",s.aperture,0.10f,0.40f);
            s.core=EditorGUILayout.Slider(radial?"中央花盘大小":"轴区宽度",s.core,0.05f,radial?0.58f:0.24f);
            s.tilt=EditorGUILayout.Slider(radial?"辐条偏转":"横纹倾斜",s.tilt,-1,1);
            if(radial)s.petals=EditorGUILayout.IntSlider("花瓣数量",s.petals,4,20);
            else
            {
                s.bend=EditorGUILayout.Slider("壳缝弯曲",s.bend,-0.68f,0.68f);
                s.asymmetry=EditorGUILayout.Slider("左右孔列密度差",s.asymmetry,-0.85f,0.85f);
                s.taper=EditorGUILayout.Slider("两端收窄",s.taper,0,0.8f);
            }
            s.variation=EditorGUILayout.Slider("局部变化",s.variation,0,1);
            s.seed=EditorGUILayout.IntSlider("变化种子",s.seed,0,999);
            EditorGUILayout.HelpBox("仅点击烘焙时生成纹理。另存新遮罩可单独调整复制的材质。覆盖会影响所有共用该遮罩的材质。",MessageType.Info);
            string path=AssetDatabase.GetAssetPath(map);
            if(GUILayout.Button("另存新遮罩并应用"))
            {
                string directory=string.IsNullOrEmpty(path)?"Assets":Path.GetDirectoryName(path);
                string save=EditorUtility.SaveFilePanelInProject("保存新结构遮罩",mat.name+"_Mask","png","请选择新文件名",directory);
                if(!string.IsNullOrEmpty(save))
                {
                    if(File.Exists(save))save=AssetDatabase.GenerateUniqueAssetPath(save);
                    var result=FrustuleBaker.Bake(save,s);
                    editor.RegisterPropertyChangeUndo("Set Frustule Mask");
                    mat.SetTexture("_Structure",result);
                    EditorUtility.SetDirty(mat);
                }
            }
            using(new EditorGUI.DisabledScope(FrustuleBaker.Read(map)==null))
            {
                if(GUILayout.Button("重新烘焙当前遮罩") &&
                   EditorUtility.DisplayDialog("重新烘焙",path+"\n将替换此遮罩，其他引用它的材质也会更新。","烘焙","取消"))
                    FrustuleBaker.Bake(path,s);
            }
            if(GUILayout.Button("从当前遮罩重读参数"))recipe=null;
        }
    }
}
