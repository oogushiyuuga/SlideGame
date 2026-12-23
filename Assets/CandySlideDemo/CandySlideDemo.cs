using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Attach to one empty GameObject in an empty 3D scene and press Play.
/// All geometry and HUD are generated. No assets or input actions required.
/// Sliding is simulated in tray coordinates; flips are assisted quarter turns.
/// </summary>
public sealed class CandySlideDemo : MonoBehaviour
{
    [Header("Sliding feel")]
    [Range(4f, 25f)] public float acceleration = 13f;
    [Range(0.05f, 3f)] public float drag = 0.48f;
    public float maxSpeed = 6f;
    [Range(0f, 1f)] public float wallBounce = 0.55f;
    [Header("Coating and flip")]
    public float coatSeconds = 0.85f;
    public float flipSeconds = 0.48f;
    public float gameSeconds = 60f;

    const float HalfX = 3.5f, HalfZ = 2.5f, Size = 0.9f, PoolRadius = 1.35f;
    readonly Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up,
        Vector3.down, Vector3.forward, Vector3.back };
    readonly string[] faceNames = { "R", "L", "TOP", "BASE", "FRONT", "BACK" };
    readonly float[] coating = new float[6];
    readonly Renderer[] faces = new Renderer[6];
    readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
    Transform tray, candy;
    Camera demoCamera;
    Vector2 position, velocity, input, tilt, lastDirection = Vector2.right;
    Quaternion orientation = Quaternion.identity, flipFrom, flipTo;
    float flipTime, remaining, deliveryTime, flashTime, sessionElapsed;
    bool flipping, delivering, ended, started, flipRequested, restartRequested;
    int score, best, completed, bottomFace = 3;
    string message = "Coat all 6 sides in the chocolate pool.";
    GUIStyle titleStyle, textStyle, smallStyle;
    Material vanilla, chocolate;
    Color cream = new Color(1f, 0.88f, 0.66f);
    Color cocoa = new Color(0.23f, 0.075f, 0.035f);
    GameObject root;

    void Start()
    {
        root = new GameObject("Candy Slide - generated demo");
        vanilla = Mat(cream); chocolate = Mat(cocoa, 0.8f);
        MakeScene();
        best = PlayerPrefs.GetInt("CandySlideDemo.Best", 0);
        ResetGame();
    }

    Material Mat(Color color, float smoothness = 0.4f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
            shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material m = new Material(shader);
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        materials.Add(m);
        return m;
    }

    GameObject Shape(string label, PrimitiveType shape, Transform parent,
        Vector3 pos, Vector3 scale, Material material)
    {
        GameObject g = GameObject.CreatePrimitive(shape);
        g.name = label;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = material;
        Destroy(g.GetComponent<Collider>());
        return g;
    }

    void MakeScene()
    {
        Material metal = Mat(new Color(0.61f, 0.73f, 0.74f), 0.8f);
        Material darkMetal = Mat(new Color(0.14f, 0.25f, 0.28f));
        Material butter = Mat(new Color(0.94f, 0.76f, 0.30f), 0.95f);
        Material table = Mat(new Color(0.19f, 0.35f, 0.35f));
        Shape("Worktop", PrimitiveType.Cube, root.transform, new Vector3(0,-0.85f,0),
            new Vector3(14,0.3f,11), table);
        tray = new GameObject("Tilted buttered tray").transform;
        tray.SetParent(root.transform, false);
        Shape("Tray base", PrimitiveType.Cube, tray, new Vector3(0,-0.14f,0),
            new Vector3(7.3f,0.28f,5.3f), metal);
        Shape("Butter film", PrimitiveType.Cube, tray, new Vector3(0,0.006f,0),
            new Vector3(6.95f,0.012f,4.95f), butter);
        Shape("Chocolate pool", PrimitiveType.Cylinder, tray, new Vector3(0,0.024f,0),
            new Vector3(PoolRadius*2,0.014f,PoolRadius*2), chocolate);
        for (int s = -1; s <= 1; s += 2)
        {
            Shape("Side rim", PrimitiveType.Cube, tray, new Vector3(s*3.62f,0.16f,0),
                new Vector3(0.18f,0.5f,5.4f), darkMetal);
            Shape("End rim", PrimitiveType.Cube, tray, new Vector3(0,0.16f,s*2.62f),
                new Vector3(7.4f,0.5f,0.18f), darkMetal);
        }
        Shape("Handle", PrimitiveType.Cube, tray, new Vector3(4.4f,-0.05f,0),
            new Vector3(1.8f,0.2f,0.55f), darkMetal);
        candy = new GameObject("Marshmallow cube").transform;
        candy.SetParent(tray, false);
        Shape("Soft centre", PrimitiveType.Cube, candy, Vector3.zero,
            Vector3.one*(Size-0.025f), vanilla);
        for (int i = 0; i < 6; i++)
        {
            GameObject f = Shape(faceNames[i], PrimitiveType.Quad, candy,
                normals[i]*(Size/2f+0.002f), Vector3.one*Size, Mat(cream));
            // A Unity Quad's front points along local -Z.
            f.transform.localRotation = Quaternion.LookRotation(-normals[i]);
            faces[i] = f.GetComponent<Renderer>();
        }
        GameObject cameraObject = new GameObject("Candy demo camera");
        cameraObject.transform.SetParent(root.transform, false);
        demoCamera = cameraObject.AddComponent<Camera>();
        demoCamera.depth = 50;
        demoCamera.clearFlags = CameraClearFlags.SolidColor;
        demoCamera.backgroundColor = new Color(0.08f,0.16f,0.19f);
        demoCamera.transform.position = new Vector3(0,10,-9.5f);
        demoCamera.transform.LookAt(new Vector3(0,0,0));
        demoCamera.orthographic = true;
        GameObject lamp = new GameObject("Demo key light");
        lamp.transform.SetParent(root.transform, false);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.3f;
        lamp.transform.rotation = Quaternion.Euler(45,-35,0);
    }

    void ResetGame()
    {
        score = completed = 0;
        remaining = Mathf.Max(10,gameSeconds);
        ended = started = delivering = flipping = false;
        deliveryTime = flashTime = sessionElapsed = 0;
        input = tilt = Vector2.zero;
        lastDirection = Vector2.right;
        message = "Move to start. Coat all 6 sides!";
        NewCandy();
    }

    void NewCandy()
    {
        for (int i = 0; i < 6; i++) coating[i] = 0;
        position = new Vector2(-1.8f,0);
        velocity = Vector2.zero;
        orientation = Quaternion.identity;
        bottomFace = 3;
        flipping = delivering = false;
        PaintFaces();
    }

    void Update()
    {
        ReadInput();
        if (restartRequested) { restartRequested = false; ResetGame(); }
        if (!started && (input.sqrMagnitude > 0.01f || flipRequested)) started = true;
        if (started && !ended)
        {
            float dt = Time.deltaTime;
            remaining = Mathf.Max(0,remaining-dt);
            sessionElapsed += dt;
            if (remaining <= 0) EndGame();
            else if (flipRequested && !flipping && !delivering) BeginFlip();
        }
        flipRequested = false;
        if (demoCamera != null)
            demoCamera.orthographicSize = Mathf.Max(5.5f,5.5f/Mathf.Max(0.5f,demoCamera.aspect));
    }

    void ReadInput()
    {
        input = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k == null) return;
        if (k.aKey.isPressed || k.leftArrowKey.isPressed) input.x--;
        if (k.dKey.isPressed || k.rightArrowKey.isPressed) input.x++;
        if (k.sKey.isPressed || k.downArrowKey.isPressed) input.y--;
        if (k.wKey.isPressed || k.upArrowKey.isPressed) input.y++;
        flipRequested |= k.spaceKey.wasPressedThisFrame;
        restartRequested |= k.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) input.x--;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) input.x++;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) input.y--;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) input.y++;
        flipRequested |= Input.GetKeyDown(KeyCode.Space);
        restartRequested |= Input.GetKeyDown(KeyCode.R);
#endif
        input = Vector2.ClampMagnitude(input,1);
        if (input.sqrMagnitude > 0.01f) lastDirection = input;
    }

    void BeginFlip()
    {
        Vector2 d = lastDirection;
        d = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x),0)
            : new Vector2(0,Mathf.Sign(d.y));
        Vector3 axis = Vector3.Cross(Vector3.up,new Vector3(d.x,0,d.y));
        flipFrom = orientation;
        flipTo = Quaternion.AngleAxis(90,axis)*orientation;
        flipTime = 0;
        flipping = true;
        velocity += d*0.65f;
    }

    void FixedUpdate()
    {
        if (tray == null) return;
        float dt = Time.fixedDeltaTime;
        tilt = Vector2.Lerp(tilt,ended ? Vector2.zero : input,1-Mathf.Exp(-9*dt));
        tray.localRotation = Quaternion.Euler(tilt.y*10,0,-tilt.x*10);
        float height = 0;
        if (started && !ended)
        {
            flashTime = Mathf.Max(0,flashTime-dt);
            if (delivering)
            {
                deliveryTime -= dt;
                if (deliveryTime <= 0) NewCandy();
            }
            else
            {
                velocity += tilt*Mathf.Max(0,acceleration)*dt;
                velocity *= Mathf.Exp(-Mathf.Max(0,drag)*dt);
                velocity = Vector2.ClampMagnitude(velocity,Mathf.Max(0.1f,maxSpeed));
                position += velocity*dt;
                Bounce(ref position.x,ref velocity.x,HalfX-Size*0.72f);
                Bounce(ref position.y,ref velocity.y,HalfZ-Size*0.72f);
                if (flipping)
                {
                    flipTime += dt;
                    float t = Mathf.Clamp01(flipTime/Mathf.Max(0.15f,flipSeconds));
                    orientation = Quaternion.Slerp(flipFrom,flipTo,t);
                    height = Mathf.Sin(t*Mathf.PI)*1.15f;
                    if (t >= 1)
                    {
                        orientation = flipTo;
                        flipping = false;
                        FindBottom();
                    }
                }
                else Coat(dt);
            }
        }
        // Freeze a partly finished toss at its current height when time expires.
        if (ended && flipping)
            height = Mathf.Sin(Mathf.Clamp01(flipTime/Mathf.Max(0.15f,flipSeconds))*Mathf.PI)*1.15f;
        candy.localPosition = new Vector3(position.x,Size/2+0.045f+height,position.y);
        candy.localRotation = orientation;
    }

    void Bounce(ref float p, ref float v, float limit)
    {
        if (Mathf.Abs(p) <= limit) return;
        p = Mathf.Clamp(p,-limit,limit);
        v = -v*wallBounce;
    }

    void FindBottom()
    {
        float bestDot = -2;
        for (int i = 0; i < 6; i++)
        {
            float dot = Vector3.Dot(orientation*normals[i],Vector3.down);
            if (dot > bestDot) { bestDot = dot; bottomFace = i; }
        }
    }

    void Coat(float dt)
    {
        // Require the entire square footprint to be inside the pool.
        if (position.magnitude > PoolRadius-Size*0.707107f || coating[bottomFace] >= 1) return;
        coating[bottomFace] = Mathf.Min(1,coating[bottomFace]+dt/Mathf.Max(0.1f,coatSeconds));
        PaintFaces();
        if (coating[bottomFace] < 1) return;
        score += 100;
        flashTime = 0.8f;
        message = "Face coated! Flip to a white side.";
        for (int i = 0; i < 6; i++) if (coating[i] < 1) return;
        score += 500;
        completed++;
        delivering = true;
        deliveryTime = 0.8f;
        velocity = Vector2.zero;
        message = "COMPLETE! +500   Next candy...";
    }

    void PaintFaces()
    {
        for (int i = 0; i < 6; i++)
            faces[i].sharedMaterial.color = Color.Lerp(cream,cocoa,coating[i]);
    }

    void EndGame()
    {
        ended = true;
        if (score > best)
        {
            best = score;
            PlayerPrefs.SetInt("CandySlideDemo.Best",best);
            PlayerPrefs.Save();
        }
        message = "TIME UP! Press R to play again.";
    }

    void OnGUI()
    {
        if (tray == null) return;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 21 };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 17 };
            titleStyle.normal.textColor = textStyle.normal.textColor = smallStyle.normal.textColor = Color.white;
        }
        Matrix4x4 oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width/1100f,Screen.height/760f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1100*scale)/2,0,0),Quaternion.identity,Vector3.one*scale);
        Panel(new Rect(18,14,1064,117),new Color(0.04f,0.09f,0.12f,0.94f));
        GUI.Label(new Rect(34,23,600,42),"BUTTER SLIDE / Chocolate workshop",titleStyle);
        GUI.Label(new Rect(34,72,680,35),"SCORE  "+score+"     BEST  "+best+"     DONE  "+completed,textStyle);
        GUI.Label(new Rect(875,31,190,42),Mathf.CeilToInt(remaining)+" sec",titleStyle);
        float bottomY = Screen.height/scale-164;
        Panel(new Rect(18,bottomY,1064,148),new Color(0.04f,0.09f,0.12f,0.94f));
        for (int i = 0; i < 6; i++)
        {
            float x = 36+i*110;
            Panel(new Rect(x,bottomY+14,99,35),Color.Lerp(cream,cocoa,coating[i]));
            if (i == bottomFace && !flipping)
                Panel(new Rect(x,bottomY+50,99,4),new Color(1,0.7f,0.2f));
            GUI.Label(new Rect(x+4,bottomY+57,100,24),faceNames[i]+" "+Mathf.RoundToInt(coating[i]*100)+"%",smallStyle);
        }
        GUI.Label(new Rect(725,bottomY+17,340,30),"WASD / Arrows : tilt tray",textStyle);
        GUI.Label(new Rect(725,bottomY+52,340,30),"SPACE : toss     R : restart",textStyle);
        GUI.Label(new Rect(36,bottomY+101,1020,32),message,textStyle);
        if (ended || !started)
        {
            Panel(new Rect(230,290,640,134),new Color(0.04f,0.09f,0.12f,0.94f));
            GUI.Label(new Rect(255,306,610,45),ended ? "FINISH!   "+score+" points" : "Slide. Toss. Dip all six sides.",titleStyle);
            GUI.Label(new Rect(255,361,610,35),ended ? "Press R to restart" : "Press WASD / arrow keys to start",textStyle);
        }
        GUI.matrix = oldMatrix;
    }

    static void Panel(Rect rect, Color color)
    {
        Color old = GUI.color; GUI.color = color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnDestroy()
    {
        if (root != null) Destroy(root);
        foreach (Material material in materials) if (material != null) Destroy(material);
    }
}
