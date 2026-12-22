// 一次性导入脚本：把 Assets/Resources/Art 下所有 PNG 设成像素精灵（Sprite / Single / PPU 16 / Point / 无压缩 / 无 Mip / Alpha Is Transparency）。
var folder = "Assets/Resources/Art";
UnityEditor.AssetDatabase.Refresh();
var guids = UnityEditor.AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
var sb = new System.Text.StringBuilder();
foreach (var guid in guids)
{
    var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
    var ti = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
    if (ti == null) { sb.Append(path).Append(":NoImporter;"); continue; }
    ti.textureType = UnityEditor.TextureImporterType.Sprite;
    ti.spriteImportMode = UnityEditor.SpriteImportMode.Single;
    ti.spritePixelsPerUnit = 16f;
    ti.filterMode = UnityEngine.FilterMode.Point;
    ti.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
    ti.mipmapEnabled = false;
    ti.alphaIsTransparency = true;
    ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
    ti.maxTextureSize = 2048;
    var st = new UnityEditor.TextureImporterSettings();
    ti.ReadTextureSettings(st);
    st.spritePixelsPerUnit = 16f;
    st.spriteAlignment = (int)UnityEngine.SpriteAlignment.Center;
    st.spritePivot = new UnityEngine.Vector2(0.5f, 0.5f);
    st.spriteMeshType = UnityEngine.SpriteMeshType.FullRect;
    ti.SetTextureSettings(st);
    ti.spritePixelsPerUnit = 16f;
    ti.SaveAndReimport();
    sb.Append(System.IO.Path.GetFileName(path)).Append('=').Append(ti.textureType).Append('/').Append(ti.spriteImportMode).Append("/ppu=").Append(ti.spritePixelsPerUnit).Append('/').Append(ti.filterMode).Append('/').Append(ti.textureCompression).Append("/mip=").Append(ti.mipmapEnabled).Append("/alpha=").Append(ti.alphaIsTransparency).Append(';');
}
return sb.ToString();
