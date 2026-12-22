using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ricalcola normali smussate (mediate per posizione e pesate per angolo) su una copia runtime
/// della mesh, eliminando gli spazi vuoti sugli spigoli vivi negli shader Outline (Inverted Hull).
/// 
/// COME USARLO:
/// Mettilo direttamente sul GameObject FIGLIO dedicato all'outline (quello con MeshFilter e materiale Outline).
/// Non serve modificare lo Shader Graph.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
public class VRSmoothOutlineMesh : MonoBehaviour
{
    private MeshFilter meshFilter;
    private Mesh runtimeMesh;

    private void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
        Mesh sourceMesh = meshFilter.sharedMesh;

        if (sourceMesh == null) return;

        if (!sourceMesh.isReadable)
        {
            Debug.LogWarning(
                $"[VRSmoothOutlineMesh] La mesh '{sourceMesh.name}' non è leggibile. " +
                "Attiva 'Read/Write' nelle Import Settings del file FBX/modello nel pannello Project.",
                this);
            return;
        }

        runtimeMesh = Instantiate(sourceMesh);
        runtimeMesh.name = $"{sourceMesh.name}_SmoothOutline";
        runtimeMesh.normals = CalculateSmoothNormals(runtimeMesh);
        meshFilter.sharedMesh = runtimeMesh;
    }

    private void OnDestroy()
    {
        if (runtimeMesh != null)
        {
            Destroy(runtimeMesh);
        }
    }

    private static Vector3[] CalculateSmoothNormals(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] originalNormals = mesh.normals;
        int[] triangles = mesh.triangles;

        // Raggruppa gli indici dei vertici che occupano la stessa posizione 3D (precisione 0.1 mm)
        var groups = new Dictionary<Vector3Int, List<int>>(vertices.Length);
        var vertexGroupKeys = new Vector3Int[vertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3Int key = QuantizePosition(vertices[i]);
            vertexGroupKeys[i] = key;

            if (!groups.TryGetValue(key, out List<int> list))
            {
                list = new List<int>(4);
                groups[key] = list;
            }

            list.Add(i);
        }

        var accumulatedNormals = new Dictionary<Vector3Int, Vector3>(groups.Count);
        foreach (Vector3Int key in groups.Keys)
        {
            accumulatedNormals[key] = Vector3.zero;
        }

        // Accumula le normali dei triangoli pesate per l'angolo al vertice:
        // evita sbilanciamenti anche su mesh asimmetriche o con più triangoli da un lato
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int i0 = triangles[i];
            int i1 = triangles[i + 1];
            int i2 = triangles[i + 2];

            Vector3 v0 = vertices[i0];
            Vector3 v1 = vertices[i1];
            Vector3 v2 = vertices[i2];

            Vector3 e01 = v1 - v0;
            Vector3 e02 = v2 - v0;
            Vector3 cross = Vector3.Cross(e01, e02);

            if (cross.sqrMagnitude < 1e-12f) continue;

            Vector3 faceNormal = cross.normalized;

            float angle0 = Vector3.Angle(e01, e02);
            float angle1 = Vector3.Angle(v0 - v1, v2 - v1);
            float angle2 = Vector3.Angle(v0 - v2, v1 - v2);

            accumulatedNormals[vertexGroupKeys[i0]] += faceNormal * angle0;
            accumulatedNormals[vertexGroupKeys[i1]] += faceNormal * angle1;
            accumulatedNormals[vertexGroupKeys[i2]] += faceNormal * angle2;
        }

        Vector3[] smoothNormals = new Vector3[vertices.Length];

        foreach (KeyValuePair<Vector3Int, List<int>> entry in groups)
        {
            Vector3 avgNormal = accumulatedNormals[entry.Key];
            bool hasValidNormal = avgNormal.sqrMagnitude > 1e-12f;
            if (hasValidNormal)
                avgNormal.Normalize();

            foreach (int index in entry.Value)
            {
                if (hasValidNormal)
                {
                    smoothNormals[index] = avgNormal;
                }
                else
                {
                    smoothNormals[index] = (originalNormals != null && index < originalNormals.Length)
                        ? originalNormals[index]
                        : Vector3.up;
                }
            }
        }

        return smoothNormals;
    }

    private static Vector3Int QuantizePosition(Vector3 v)
    {
        return new Vector3Int(
            Mathf.RoundToInt(v.x * 10000f),
            Mathf.RoundToInt(v.y * 10000f),
            Mathf.RoundToInt(v.z * 10000f));
    }
}