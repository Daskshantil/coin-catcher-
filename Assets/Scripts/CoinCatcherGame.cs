using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class CoinCatcherGame : MonoBehaviour
{
    enum Mode { Ready, Playing, Paused, Over }
    sealed class FallingItem
    {
        public GameObject root;
        public float speed;
        public bool hazard;
        public float wobble;
        public float phase;
    }

    const float FieldWidth = 12f, FieldHeight = 18f;
    readonly List<FallingItem> items = new List<FallingItem>();
    Mode mode = Mode.Ready;
    Camera cam;
    Canvas canvas;
    RectTransform basket;
    Text scoreText, timeText, livesText, bestText, messageText, hintText;
    GameObject overlay, pauseButton;
    Sprite coinSprite, bombSprite;
    float elapsed, spawnClock, basketX;
    int score, lives = 3, best;

    void Start()
    {
        Application.targetFrameRate = 60;
        best = PlayerPrefs.GetInt("coin-catcher-best", 0);
        BuildWorld();
        ShowReady();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
        {
            if (mode == Mode.Ready || mode == Mode.Over) StartGame();
            else if (mode == Mode.Paused) ResumeGame();
        }
        if (mode != Mode.Playing) return;
        float dt = Time.deltaTime;
        elapsed += dt;
        spawnClock -= dt;
        if (spawnClock <= 0f) { SpawnItem(); spawnClock = Mathf.Max(.34f, 1.05f - elapsed * .008f); }
        UpdateBasket(dt);
        UpdateItems(dt);
        UpdateHud();
        if (elapsed >= 60f) EndGame("TIME'S UP");
    }

    void BuildWorld()
    {
        cam = Camera.main;
        if (cam == null) { GameObject c = new GameObject("Main Camera"); c.tag = "MainCamera"; cam = c.AddComponent<Camera>(); }
        cam.orthographic = true; cam.orthographicSize = FieldHeight / 2f; cam.backgroundColor = new Color(.035f, .075f, .16f); cam.transform.position = new Vector3(0, 0, -10);
        coinSprite = MakeDisc(new Color(1f, .73f, .18f), new Color(1f, .91f, .46f));
        bombSprite = MakeDisc(new Color(.95f, .26f, .34f), new Color(1f, .58f, .5f));
        CreateRect("Back glow", new Vector2(0, 0), new Vector2(11.2f, 17.2f), new Color(.055f,.12f,.23f), -2);
        for (int i=0;i<22;i++) { float x=Mathf.Sin(i*32.1f)*5.1f, y=Mathf.Cos(i*17.7f)*8f; CreateRect("Star",new Vector2(x,y),new Vector2(.045f,.045f),new Color(.25f,.55f,.76f,.55f),-1); }
        CreateRect("Ground", new Vector2(0,-8.48f), new Vector2(11.2f,.16f), new Color(.12f,.68f,.78f), 0);
        BuildCanvas();
    }

    void BuildCanvas()
    {
        GameObject co = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = co.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        CanvasScaler scaler = co.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(900,1600); scaler.matchWidthOrHeight = .5f;
        scoreText = MakeText("Score", "000", 46, new Vector2(0,1), new Vector2(.5f,1), new Vector2(0,-48), new Vector2(300,64), new Color(1f,.82f,.34f), FontStyle.Bold);
        timeText = MakeText("Timer", "01:00", 27, new Vector2(1,1), new Vector2(1,1), new Vector2(-110,-48), new Vector2(160,55), Color.white, FontStyle.Bold);
        livesText = MakeText("Lives", "♥ ♥ ♥", 25, new Vector2(0,1), new Vector2(0,1), new Vector2(120,-48), new Vector2(190,55), new Color(1f,.38f,.48f), FontStyle.Bold);
        bestText = MakeText("Best", "BEST  0", 17, new Vector2(.5f,1), new Vector2(.5f,1), new Vector2(0,-98), new Vector2(250,34), new Color(.62f,.78f,.9f), FontStyle.Bold);
        pauseButton = MakeButton("Pause", "Ⅱ", new Vector2(1,1), new Vector2(1,1), new Vector2(-48,-119), new Vector2(64,64), PauseGame);
        basket = MakeUIRect("Basket", new Vector2(.5f,0), new Vector2(.5f,0), new Vector2(0,145), new Vector2(180,68), new Color(.18f,.82f,.84f));
        MakeUIRect("Basket lip", new Vector2(.5f,0), new Vector2(.5f,0), new Vector2(0,178), new Vector2(202,12), new Color(.66f,.98f,.94f));
        overlay = new GameObject("Overlay", typeof(RectTransform), typeof(Image)); overlay.transform.SetParent(canvas.transform,false);
        RectTransform ort=overlay.GetComponent<RectTransform>(); ort.anchorMin=Vector2.zero; ort.anchorMax=Vector2.one; ort.offsetMin=Vector2.zero; ort.offsetMax=Vector2.zero;
        overlay.GetComponent<Image>().color=new Color(.018f,.045f,.1f,.87f);
        messageText=MakeText("Overlay message","",48,new Vector2(.5f,.62f),new Vector2(.5f,.62f),Vector2.zero,new Vector2(760,250),Color.white,FontStyle.Bold);
        hintText=MakeText("Overlay hint","",22,new Vector2(.5f,.43f),new Vector2(.5f,.43f),Vector2.zero,new Vector2(760,90),new Color(.68f,.82f,.94f),FontStyle.Normal);
        MakeButton("Play button","PLAY",new Vector2(.5f,.29f),new Vector2(.5f,.29f),Vector2.zero,new Vector2(300,78),StartGame);
        overlay.SetActive(false);
    }

    Text MakeText(string name,string value,int size,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 dims,Color color,FontStyle style)
    {
        GameObject g=new GameObject(name,typeof(RectTransform),typeof(Text)); g.transform.SetParent(canvas.transform,false); RectTransform r=g.GetComponent<RectTransform>(); r.anchorMin=r.anchorMax=anchor; r.pivot=pivot; r.anchoredPosition=pos; r.sizeDelta=dims;
        Text t=g.GetComponent<Text>(); t.text=value; t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize=size; t.fontStyle=style; t.color=color; t.alignment=TextAnchor.MiddleCenter; t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Overflow; return t;
    }
    RectTransform MakeUIRect(string name,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 dims,Color color)
    {
        GameObject g=new GameObject(name,typeof(RectTransform),typeof(Image)); g.transform.SetParent(canvas.transform,false); RectTransform r=g.GetComponent<RectTransform>(); r.anchorMin=r.anchorMax=anchor; r.pivot=pivot; r.anchoredPosition=pos; r.sizeDelta=dims; g.GetComponent<Image>().color=color; return r;
    }
    GameObject MakeButton(string name,string label,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 dims,UnityEngine.Events.UnityAction action)
    {
        GameObject g=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button)); g.transform.SetParent(name == "Play button" && overlay != null ? overlay.transform : canvas.transform,false);
        RectTransform r=g.GetComponent<RectTransform>(); r.anchorMin=r.anchorMax=anchor; r.pivot=pivot; r.anchoredPosition=pos; r.sizeDelta=dims;
        Image im=g.GetComponent<Image>(); im.color=new Color(.08f,.72f,.72f); Button b=g.GetComponent<Button>(); b.targetGraphic=im; b.onClick.AddListener(action);
        GameObject tx=new GameObject("Label",typeof(RectTransform),typeof(Text)); tx.transform.SetParent(g.transform,false); RectTransform tr=tx.GetComponent<RectTransform>(); tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=tr.offsetMax=Vector2.zero; Text t=tx.GetComponent<Text>(); t.text=label;t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=25;t.fontStyle=FontStyle.Bold;t.color=Color.white;t.alignment=TextAnchor.MiddleCenter; return g;
    }
    Sprite MakeDisc(Color outer,Color inner)
    {
        int n=64; Texture2D tex=new Texture2D(n,n,TextureFormat.RGBA32,false); tex.filterMode=FilterMode.Bilinear;
        for(int y=0;y<n;y++) for(int x=0;x<n;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(n/2f,n/2f))/(n*.5f);Color c=d>.93f?new Color(0,0,0,0):Color.Lerp(inner,outer,d);tex.SetPixel(x,y,c);} tex.Apply();return Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
    }
    void CreateRect(string name,Vector2 pos,Vector2 scale,Color color,int order)
    { GameObject g=new GameObject(name);g.transform.position=pos;g.transform.localScale=scale;var sr=g.AddComponent<SpriteRenderer>();sr.sprite=WhiteSprite();sr.color=color;sr.sortingOrder=order; }
    Sprite whiteSprite;
    Sprite WhiteSprite(){if(whiteSprite==null){Texture2D t=Texture2D.whiteTexture;whiteSprite=Sprite.Create(t,new Rect(0,0,1,1),new Vector2(.5f,.5f),1);}return whiteSprite;}

    void ShowReady()
    {
        overlay.SetActive(true); messageText.text="COIN CATCHER"; messageText.fontSize=54;
        hintText.text="Catch the gold. Dodge the red bombs.\nMove with ← → / A D or drag your finger.";
        SetButtonLabel("Play button","START GAME");
    }
    void StartGame()
    {
        ClearItems(); score=0;lives=3;elapsed=0;spawnClock=.4f;basketX=0;mode=Mode.Playing;overlay.SetActive(false);UpdateHud();
    }
    void PauseGame()
    {
        if(mode==Mode.Playing){mode=Mode.Paused;overlay.SetActive(true);messageText.text="PAUSED";messageText.fontSize=54;hintText.text="Take a breather. Your run is waiting.";SetButtonLabel("Play button","RESUME");GetButton("Play button").onClick.RemoveAllListeners();GetButton("Play button").onClick.AddListener(ResumeGame);}
    }
    void ResumeGame(){if(mode==Mode.Paused){mode=Mode.Playing;overlay.SetActive(false);GetButton("Play button").onClick.RemoveAllListeners();GetButton("Play button").onClick.AddListener(StartGame);}}
    void EndGame(string title)
    {
        mode=Mode.Over; if(score>best){best=score;PlayerPrefs.SetInt("coin-catcher-best",best);PlayerPrefs.Save();}
        overlay.SetActive(true);messageText.text=title;messageText.fontSize=52;hintText.text="You caught "+score+" coins\nBEST  "+best;SetButtonLabel("Play button","PLAY AGAIN");GetButton("Play button").onClick.RemoveAllListeners();GetButton("Play button").onClick.AddListener(StartGame);UpdateHud();
    }
    void SetButtonLabel(string name,string label){Transform t=overlay.transform.Find(name+"/Label");if(t!=null)t.GetComponent<Text>().text=label;Button b=GetButton(name);b.onClick.RemoveAllListeners();b.onClick.AddListener(mode==Mode.Paused?(UnityEngine.Events.UnityAction)ResumeGame:StartGame);}
    Button GetButton(string name){return overlay.transform.Find(name).GetComponent<Button>();}
    void UpdateBasket(float dt)
    {
        float h=Input.GetAxisRaw("Horizontal"); if(Mathf.Abs(h)>.1f){basketX+=h*8.8f*dt;}
        if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.P))PauseGame();
        if(Input.GetMouseButton(0)){Vector3 p=cam.ScreenToWorldPoint(Input.mousePosition);basketX=Mathf.Lerp(basketX,p.x,Mathf.Clamp01(dt*16));}
        if(Input.touchCount>0){Vector3 p=cam.ScreenToWorldPoint(Input.GetTouch(0).position);basketX=Mathf.Lerp(basketX,p.x,Mathf.Clamp01(dt*16));}
        basketX=Mathf.Clamp(basketX,-4.55f,4.55f);
        RectTransform rt=basket; float canvasWidth=((RectTransform)canvas.transform).rect.width; rt.anchoredPosition=new Vector2((basketX/FieldWidth+.5f)*canvasWidth,145);
    }
    void SpawnItem()
    {
        bool hazard=Random.value<Mathf.Min(.32f,.12f+elapsed*.003f);GameObject g=new GameObject(hazard?"Bomb":"Coin");g.transform.position=new Vector3(Random.Range(-4.9f,4.9f),9.6f,0);g.transform.localScale=Vector3.one*(hazard?.68f:.58f);
        SpriteRenderer sr=g.AddComponent<SpriteRenderer>();sr.sprite=hazard?bombSprite:coinSprite;sr.sortingOrder=2;
        if(hazard){GameObject fuse=new GameObject("Fuse");fuse.transform.SetParent(g.transform,false);fuse.transform.localPosition=new Vector3(0,.38f,0);fuse.transform.localScale=new Vector3(.16f,.36f,1);var fr=fuse.AddComponent<SpriteRenderer>();fr.sprite=WhiteSprite();fr.color=new Color(.24f,.22f,.3f);fr.sortingOrder=3;}
        items.Add(new FallingItem{root=g,speed=Random.Range(3.2f,4.5f)+elapsed*.035f,hazard=hazard,wobble=Random.Range(.35f,.8f),phase=Random.value*6.28f});
    }
    void UpdateItems(float dt)
    {
        for(int i=items.Count-1;i>=0;i--){FallingItem it=items[i];Transform tr=it.root.transform;Vector3 p=tr.position;p.y-=it.speed*dt;p.x+=Mathf.Sin(Time.time*2.4f+it.phase)*it.wobble*dt;tr.position=p;
            bool hit=p.y< -6.65f && p.y> -7.75f && Mathf.Abs(p.x-basketX)<(it.hazard?1.1f:1.15f);
            if(hit){if(it.hazard){lives--;if(lives<=0){Destroy(it.root);items.RemoveAt(i);EndGame("BOMB! GAME OVER");return;}}else{score+=10;}Destroy(it.root);items.RemoveAt(i);continue;}
            if(p.y< -9.3f){if(!it.hazard){lives--;if(lives<=0){Destroy(it.root);items.RemoveAt(i);EndGame("OUT OF LIVES");return;}}Destroy(it.root);items.RemoveAt(i);}
        }
    }
    void UpdateHud(){scoreText.text=score.ToString("000");int remain=Mathf.Max(0,60-Mathf.FloorToInt(elapsed));timeText.text="0:"+remain.ToString("00");livesText.text=(lives>0?"♥ ":"")+(lives>1?"♥ ":"")+(lives>2?"♥":"");bestText.text="BEST  "+best;}
    void ClearItems(){foreach(var i in items)if(i.root)Destroy(i.root);items.Clear();}
}
