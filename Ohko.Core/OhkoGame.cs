using System;
using LDtk;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using nkast.Aether.Physics2D.Dynamics;

namespace Ohko.Core;

public class OhkoGame : Game
{
    private readonly GraphicsDeviceManager _graphics;

    private readonly Point _gameBounds = new Point(500, 1000);

    private ControlPad _controlPad = null!;
    private SpriteBatch _spriteBatch = null!;
    private Hero _hero = null!;
    private Hero _opponent = null!;
    private readonly EntityManager _entityManager = new();
    private LevelManager _levelManager = null!;
    private Camera camera = null!;
    private World _physicsWorld = null!;
    private Hud _hud = null!;
    private KoScreen _koScreen = null!;
    private readonly Logo _logo = new();
    private SplashScreen _splash = null!;
    private HeroBot _bot = null!;

    // Personas for the current match; see HeroRoster.
    private const string PlayerHero = "Karate";
    private const string OpponentHero = "Karate";

    /// <summary>Center-to-center distance between the fighters at the start of a round.</summary>
    private const float SpawnDistance = 32f;

    /// <summary>
    /// Set by the platform: the bottom safe-area inset as a fraction of the screen height
    /// (e.g. the iPhone home indicator area). Read every update, since it's only known once
    /// the window is laid out. Null or 0 on platforms without one.
    /// </summary>
    public Func<float>? BottomSafeAreaFraction { get; set; }

    /// <summary>
    /// Extra space above the safe area, as a fraction of the screen height, applied only when
    /// there is a safe area. Swipes that end close to the home indicator still trigger Reachability.
    /// </summary>
    private const float ExtraBottomMargin = 0.03f;

    /// <summary>Screen width the camera zoom was tuned for (the desktop window).</summary>
    private const float ReferenceScreenWidth = 500f;

    /// <summary>Camera Y that puts the floor just above the control pad when there's no bottom margin.</summary>
    private float _cameraBaseY;

    public OhkoGame(bool isFullScreen)
    {
        if (isFullScreen)
        {
            _gameBounds.X = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Width;
            _gameBounds.Y = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode.Height;
        }

        _graphics = new GraphicsDeviceManager(this);
        _graphics.IsFullScreen = isFullScreen;
        _graphics.PreferredBackBufferWidth = _gameBounds.X;
        _graphics.PreferredBackBufferHeight = _gameBounds.Y;
        _graphics.SupportedOrientations = DisplayOrientation.Portrait;
        _graphics.ApplyChanges();

        Content.RootDirectory = "Content";

        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        // Shipped next to the built content on every platform; in the browser only files under
        // Content/ are staged into the virtual file system.
        var worldFile = LDtkFile.FromFile(System.IO.Path.Combine(Content.RootDirectory, "ohko.ldtk"));

        _physicsWorld = new World()
        {
            Gravity = Vector2.Zero.Into(),
        };

        _hero = HeroRoster.Create(PlayerHero, _physicsWorld);
        _entityManager.Add(_hero);
        _controlPad = new ControlPad(_hero);

        _opponent = HeroRoster.Create(OpponentHero, _physicsWorld);
        _entityManager.Add(_opponent);
        _bot = new HeroBot(_opponent);
        _entityManager.Add(_bot);

        _hero.Face = _opponent;
        _opponent.Face = _hero;

        _hud = new Hud(_hero, _opponent);
        _koScreen = new KoScreen(_hero, _opponent, _logo);
        _splash = new SplashScreen(_logo);

        base.Initialize();

        _levelManager = new LevelManager(worldFile, _physicsWorld);
        _levelManager.Load("Level1", GraphicsDevice, _spriteBatch, Content);

        camera = new Camera(GraphicsDevice);
        camera.Zoom = _graphics.GraphicsDevice.Viewport.Width / 100f;

        var unscaledYOffset = _graphics.GraphicsDevice.Viewport.Height * 0.6f - (_graphics.GraphicsDevice.Viewport.Height / 2f);

        camera.Position = _levelManager.Level.Position.ToVector2()
                          + new Vector2(
                              _levelManager.Level.Size.X / 2f,
                              _levelManager.Level.Size.Y - (unscaledYOffset / camera.Zoom) - 20);
        _cameraBaseY = camera.Position.Y;

        StartRound();
        _splash.Show();
    }

    private void StartRound()
    {
        // Stand both fighters on the floor, centered in the arena, facing each other.
        _hero.Reset(SpawnPoint(_hero, -SpawnDistance / 2f));
        _opponent.Reset(SpawnPoint(_opponent, SpawnDistance / 2f));
        _hero.FaceOpponent();
        _opponent.FaceOpponent();

        camera.Position = new Vector2(_levelManager.CenterX, camera.Position.Y);
        camera.Update();

        _bot.Reset();
        _controlPad.Reset();
        _hud.Reset();
        _koScreen.Reset();
    }

    private Vector2 SpawnPoint(Hero hero, float offsetFromCenter)
    {
        // Half a pixel above the floor so the collision box doesn't start inside it.
        return new Vector2(
            _levelManager.CenterX + offsetFromCenter,
            _levelManager.FloorY - hero.FootOffset - 0.5f);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _controlPad.LoadContent(Content, GraphicsDevice);
        _entityManager.LoadContent(Content, GraphicsDevice);
        _hud.LoadContent(GraphicsDevice);
        _logo.LoadContent(Content);
    }

    protected override void Update(GameTime gameTime)
    {
        _splash.Update(gameTime);
        if (_splash.IsBlocking)
        {
            base.Update(gameTime);
            return;
        }

        _koScreen.Update(gameTime);

        if (_koScreen.RestartRequested)
        {
            StartRound();
        }

        if (!_koScreen.IsFrozen)
        {
            _physicsWorld.Step((float)gameTime.ElapsedGameTime.TotalSeconds);

            // Player input only counts while the round is live.
            if (_koScreen.Phase == KoScreen.MatchPhase.Fighting)
            {
                _controlPad.Update(ScreenSize, gameTime, BottomMarginPixels());
            }

            _entityManager.Update(gameTime);

            UpdateCamera(gameTime);
        }

        _hud.Update(gameTime);

        base.Update(gameTime);
    }

    /// <summary>
    /// Actual size of the screen in pixels. Not the requested window size: in the browser the
    /// canvas decides the back buffer size.
    /// </summary>
    private Point ScreenSize => new(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

    private int BottomMarginPixels()
    {
        var fraction = BottomSafeAreaFraction?.Invoke() ?? 0f;
        if (fraction <= 0f)
        {
            return 0;
        }

        return (int)Math.Ceiling((fraction + ExtraBottomMargin) * ScreenSize.Y);
    }

    public void UpdateCamera(GameTime gameTime)
    {
        // --- POSITION ---
        // The control pad is moved up by the bottom margin (iOS home indicator), so move the
        // arena up on screen by the same number of pixels to keep the floor just above the pad.
        float targetX = (_hero.Position.X + _opponent.Position.X) / 2f;
        camera.Position = new Vector2(
            MathHelper.Lerp(camera.Position.X, targetX, 0.1f),
            _cameraBaseY + BottomMarginPixels() / camera.Zoom
        );

        // --- ZOOM ---
        // Tuned for the 500 px wide desktop window; scaled by screen width so other screens
        // (e.g. a ~1080 px wide phone) frame the fight the same way.
        var screenScale = GraphicsDevice.Viewport.Width / ReferenceScreenWidth;
        var distance = Math.Abs(_hero.Position.X - _opponent.Position.X);
        var targetZoom = 200 / distance;
        targetZoom = MathHelper.Clamp(targetZoom, 2.5f, 5) * screenScale;
        camera.Zoom = MathHelper.Lerp(camera.Zoom, targetZoom, 0.1f);

        camera.Update();
    }

    protected override void Draw(GameTime gameTime)
    {
        _levelManager.Draw(GraphicsDevice, camera);

        _spriteBatch.Begin(SpriteSortMode.FrontToBack, null, SamplerState.PointClamp, transformMatrix: camera.Transform);

        _entityManager.Draw(_spriteBatch);

        _spriteBatch.End();

        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _controlPad.Draw(_spriteBatch);
        _spriteBatch.End();

        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        _hud.Draw(_spriteBatch, GraphicsDevice.Viewport);
        _koScreen.Draw(_spriteBatch, _hud.Pixel, GraphicsDevice.Viewport);
        _splash.Draw(_spriteBatch, _hud.Pixel, GraphicsDevice.Viewport);
        _spriteBatch.End();

        base.Draw(gameTime);
    }
}