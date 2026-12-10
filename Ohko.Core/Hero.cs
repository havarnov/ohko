using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AsepriteDotNet.Aseprite;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Aseprite;
using nkast.Aether.Physics2D.Dynamics;

namespace Ohko.Core;

public abstract class Hero : IEntity
{
    protected Hero(World world)
    {
        Body = world.CreateBody(Vector2.Zero.Into(), 0f, BodyType.Dynamic);
        Body.FixedRotation = true;
    }

    private Body Body { get; }

    public Vector2 Position
    {
        get => Body.Position.Into();
        set => Body.Position = value.Into();
    }

    private Vector2 Velocity { get; set; } = Vector2.Zero;

    public readonly Dictionary<string, Animation> _animations = new();

    private static Vector2 CenterOffset(
        Rectangle a,
        Rectangle b)
    {
        // Center of A
        var aCenterX = a.Left + a.Width * 0.5f;
        var aCenterY = a.Top + a.Height * 0.5f;

        // Center of B
        var bCenterX = b.Left + b.Width * 0.5f;
        var bCenterY = b.Top + b.Height * 0.5f;

        // Vector from A -> B
        var dx = bCenterX - aCenterX;
        var dy = bCenterY - aCenterY;

        return new Vector2(dx, dy);
    }

    public string CurrentAnimation
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            if (field is not null)
            {
                _animations[field].AnimatedSprite.Stop();
                _animations[field].AnimatedSprite.Reset();
                _animations[field].AnimatedSprite.OnFrameEnd = null;
                _animations[field].AnimatedSprite.OnFrameBegin = null;
                _animations[field].AnimatedSprite.OnAnimationBegin = null;
            }

            field = value;
            _attackId++;

            var animationName = value;
            var currentAnimation = _animations[field];
            currentAnimation.AnimatedSprite.OnFrameBegin += _ =>
            {
                // Frames without collision boxes (e.g. hit/KO frames) keep the previous body shape,
                // so the hero doesn't fall through the floor.
                if (!currentAnimation.CurrentFrame.Any(c => c is CollisionBoxConfig))
                {
                    return;
                }

                foreach (var fixture in Body.FixtureList.ToArray())
                {
                    Body.Remove(fixture);
                }

                foreach (var frameConfig in currentAnimation.CurrentFrame)
                {
                    switch (frameConfig)
                    {
                        case CollisionBoxConfig collisionBox:
                            Body.CreateRectangle(
                                collisionBox.Rectangle.Size.X,
                                collisionBox.Rectangle.Size.Y,
                                1f,
                                CenterOffset(new Rectangle(0, 0, currentAnimation.AnimatedSprite.CurrentFrame.TextureRegion.Bounds.Width, currentAnimation.AnimatedSprite.CurrentFrame.TextureRegion.Bounds.Height),
                                    _isFacingLeft
                                    ? new Rectangle(currentAnimation.AnimatedSprite.CurrentFrame.TextureRegion.Bounds.Width - collisionBox.Rectangle.X - collisionBox.Rectangle.Width, collisionBox.Rectangle.Y, collisionBox.Rectangle.Width, collisionBox.Rectangle.Height)
                                    : collisionBox.Rectangle)
                                    .Into());
                            break;
                    }
                }
            };

            currentAnimation.AnimatedSprite.FlipHorizontally = _isFacingLeft;
            currentAnimation.AnimatedSprite.Stop();
            currentAnimation.AnimatedSprite.Reset();

            currentAnimation.AnimatedSprite.Play();

            currentAnimation.AnimatedSprite.OnAnimationBegin = _ =>
            {
                var start = currentAnimation.AnimatedSprite.CurrentFrame.FrameIndex;
                var count = currentAnimation.AnimatedSprite.FrameCount;
                var end = start + count - 1;
                currentAnimation.AnimatedSprite.OnFrameEnd += _ =>
                {
                    if (currentAnimation.AnimatedSprite.CurrentFrame.FrameIndex == end)
                    {
                        if (IsKnockedOut && animationName == KnockedOutRestAnimation)
                        {
                            currentAnimation.AnimatedSprite.Pause();
                            return;
                        }

                        CurrentAnimation = currentAnimation.AutomaticContinuation ?? GetIdleAnimation();
                    }
                };
            };
        }
    }

    public abstract string Name { get; }
    protected abstract string AsepriteFile { get; }
    protected abstract string AsepriteConfigFile { get; }
    protected abstract string GetIdleAnimation();
    protected abstract Dictionary<string, string?> AutomaticContinuations { get; }
    protected abstract List<ComboConfig> ComboConfigs { get; }

    /// <summary>Animation played when taking a non-lethal hit. Input is ignored while it plays.</summary>
    protected abstract string HitAnimation { get; }

    /// <summary>Animation played when knocked out.</summary>
    protected abstract string KnockedOutAnimation { get; }

    /// <summary>Animation the knocked out hero ends up in (held on its last frame).</summary>
    protected abstract string KnockedOutRestAnimation { get; }

    /// <summary>Damage dealt by a single attack animation when its hit box connects.</summary>
    protected abstract int GetAttackDamage(string animation);

    public virtual int MaxHealth => 100;

    public int Health { get; private set; }

    public bool IsKnockedOut => Health <= 0;

    public event Action<Hero>? KnockedOut;

    // Incremented every time an animation starts, so one attack only deals damage once
    // even though its hit box overlaps the opponent for several frames.
    private int _attackId;
    private int? _lastDamagingAttackId;
    public Hero Face { get; set; } = null!;

    public bool _isFacingLeft
    {
        get;
        private set
        {
            _animations[CurrentAnimation].AnimatedSprite.FlipHorizontally = value;
            field = value;
        }
    } = false;

    public void LoadContent(ContentManager content, GraphicsDevice graphicsDevice)
    {
        var model = JsonSerializer.Deserialize<AsepriteFrameConfigFileDeserializationModel>(
                        File.ReadAllText($"Content/{AsepriteConfigFile}"),
                        new JsonSerializerOptions()
                        {
                            PropertyNameCaseInsensitive = true,
                        })
                    ?? throw new InvalidOperationException();

        var file = content.Load<AsepriteFile>(AsepriteFile);
        var spriteSheet = file.CreateSpriteSheet(graphicsDevice, onlyVisibleLayers: true);

        foreach (var tag in file.Tags)
        {
            var animatedSprite = spriteSheet.CreateAnimatedSprite(tag.Name);
            var frameConfigDict = new Dictionary<int, List<FrameConfig>>();

            var relevant =
                model.UserModels?
                    .Where(u =>
                        u.Frames?.Any(f => f.FrameIndex >= tag.From && f.FrameIndex <= tag.To) == true)
                ?? [];

            foreach (var userModel in relevant)
            {
                if (userModel.Value is null)
                {
                    continue;
                }

                var userModelData = userModel.Value.Value.Deserialize<UserDataValue>();

                foreach (var frame in userModel.Frames?.Where(f => f.FrameIndex >= tag.From && f.FrameIndex <= tag.To) ?? [])
                {
                    if (!frameConfigDict.TryGetValue(frame.FrameIndex, out var configs))
                    {
                        configs = [];
                        frameConfigDict[frame.FrameIndex] = configs;
                    }

                    switch (userModelData)
                    {
                        case CollisionUserDataValue:
                            if (frame.Rectangle is null)
                            {
                                throw new Exception("Collision user data doesn't have a rectangle");
                            }

                            configs.Add(new CollisionBoxConfig
                            {
                                Rectangle = new Rectangle(frame.Rectangle.X, frame.Rectangle.Y,  frame.Rectangle.Width, frame.Rectangle.Height),
                            });
                            break;
                        case MoveEffectUserDataValue moveEffect:
                            configs.Add(new MoveEffectConfig
                            {
                                Vector = moveEffect.Vector,
                                Speed = moveEffect.Speed,
                            });
                            break;
                        case HitBoxUserDataValue hitBox:
                            if (frame.Rectangle is null)
                            {
                                throw new Exception("HitBox user data doesn't have a rectangle");
                            }

                            configs.Add(new HitBoxConfig
                            {
                                Rectangle = new Rectangle(frame.Rectangle.X, frame.Rectangle.Y,  frame.Rectangle.Width, frame.Rectangle.Height),
                            });
                            break;
                        case HurtBoxUserDataValue hurtBox:
                            if (frame.Rectangle is null)
                            {
                                throw new Exception("HurtBox user data doesn't have a rectangle");
                            }

                            configs.Add(new HurtBoxConfig
                            {
                                Rectangle = new Rectangle(frame.Rectangle.X, frame.Rectangle.Y,  frame.Rectangle.Width, frame.Rectangle.Height),
                            });
                            break;
                        default:
                            throw new ArgumentException($"Unknown user data type: {userModelData}");
                    }
                }
            }

            _animations[tag.Name] = new Animation
            {
                AnimatedSprite = animatedSprite,
                FrameConfigs = frameConfigDict,
                AutomaticContinuation = AutomaticContinuations.GetValueOrDefault(tag.Name),
                Hero = this,
            };
        }

        Reset(Position);
    }

    public void Reset(Vector2 position)
    {
        Health = MaxHealth;
        _comboQueue.Clear();
        _knockbackVector = null;
        _knockbackTimeRemaining = TimeSpan.Zero;
        _lastDamagingAttackId = null;
        Position = position;
        Body.LinearVelocity = Vector2.Zero.Into();
        CurrentAnimation = GetIdleAnimation();
    }

    private bool lockOrientation = false;

    public void Update(GameTime gameTime)
    {
        if (_comboQueue.TryDequeue(out var combo) && !IsKnockedOut && CurrentAnimation != HitAnimation)
        {
            Apply(combo);
        }

        if (!IsKnockedOut)
        {
            Face.Hit(_attackId, GetAttackDamage(CurrentAnimation), GetHitBoxes());
        }

        lockOrientation = false;
        Velocity = Vector2.Zero;

        if (_knockbackVector is not null && _knockbackTimeRemaining > TimeSpan.Zero)
        {
            var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            if (_knockbackTimeRemaining > TimeSpan.Zero)
            {
                Velocity += _knockbackVector.Value * dt * 0.5f;
                _knockbackTimeRemaining -= gameTime.ElapsedGameTime;
                if (_knockbackTimeRemaining < TimeSpan.Zero)
                {
                    _knockbackTimeRemaining = TimeSpan.Zero;
                }
            }
        }

        foreach (var moveEffect in _animations[CurrentAnimation].Current<MoveEffectConfig>())
        {
            var vector = moveEffect.Vector * new Vector2(_isFacingLeft ? -1 : 1, 1);
            vector.Normalize();
            Velocity += vector * moveEffect.Speed * 0.7f;
            lockOrientation = true;
        }

        if (!lockOrientation)
        {
            if (Face.Position.X < Position.X)
            {
                _isFacingLeft = true;
            }
            else
            {
                _isFacingLeft = false;
            }
        }

        if (Velocity != Vector2.Zero)
        {
            Body.LinearVelocity = Velocity.Into() * 50;
        }
        else
        {
            Body.LinearVelocity = new Vector2(0, 30).Into();
        }

        _animations[CurrentAnimation].AnimatedSprite.Update(gameTime);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        var animation = _animations[CurrentAnimation];
        var spritePosition = Position - (animation.AnimatedSprite.CurrentFrame.TextureRegion.Bounds.Size.ToVector2() / 2);
        spriteBatch.Draw(
            animation.AnimatedSprite.TextureRegion,
            spritePosition,
            animation.AnimatedSprite.Color * animation.AnimatedSprite.Transparency,
            animation.AnimatedSprite.Rotation,
            Vector2.Zero,
            animation.AnimatedSprite.Scale,
            animation.AnimatedSprite.SpriteEffects,
            layerDepth: 0.8f);
    }

    private void Apply(List<ControlPad.ButtonPosition> result)
    {
        if (ComboConfigs.FirstOrDefault(c => ToUInt128(c.Buttons) == ToUInt128(result)) is { } comboConfig)
        {
            CurrentAnimation = comboConfig.AnimationName;
        }
    }

     private Vector2? _knockbackVector = null;
     private TimeSpan _knockbackTimeRemaining = TimeSpan.Zero;

     private void Hit(int attackId, int damage, List<HitBoxConfig> hitBoxes)
     {
         if (IsKnockedOut)
         {
             return;
         }

         Vector2? newKnockbackVector = null;
         foreach (var hitBox in hitBoxes)
         {
             foreach (var hurtBox in _animations[CurrentAnimation].Current<HurtBoxConfig>())
             {
                 if (hurtBox.Rectangle.Intersects(hitBox.Rectangle))
                 {
                     var top = Math.Max(hitBox.Rectangle.Top, hurtBox.Rectangle.Top);
                     var bottom = Math.Min(hitBox.Rectangle.Bottom, hurtBox.Rectangle.Bottom);
                     var yP = Math.Abs(bottom - top) / (float)hurtBox.Rectangle.Height;

                     var left = Math.Max(hitBox.Rectangle.Left, hitBox.Rectangle.Left);
                     var right = Math.Min(hitBox.Rectangle.Right, hitBox.Rectangle.Right);
                     var xP = Math.Abs(right - left) / (float)hitBox.Rectangle.Width;
                     if (!_isFacingLeft)
                     {
                         xP = -xP;
                     }

                     var v = new Vector2(xP, -yP);

                     if (newKnockbackVector is null)
                     {
                         newKnockbackVector = v;
                     }
                     else
                     {
                         newKnockbackVector += v;
                     }
                 }
             }
         }

         if (newKnockbackVector is not null)
         {
             newKnockbackVector?.Normalize();
             newKnockbackVector *= new Vector2(300, 500);
             // 60fps == 0.06 fpms == 16.67 mspf
             _knockbackTimeRemaining = TimeSpan.FromMilliseconds(3 * 16.67);
             _knockbackVector = newKnockbackVector;

             if (_lastDamagingAttackId != attackId)
             {
                 _lastDamagingAttackId = attackId;
                 TakeDamage(damage);
             }
         }
     }

     private void TakeDamage(int damage)
     {
         Health = Math.Max(0, Health - damage);
         _comboQueue.Clear();

         if (IsKnockedOut)
         {
             CurrentAnimation = KnockedOutAnimation;
             KnockedOut?.Invoke(this);
         }
         else
         {
             CurrentAnimation = HitAnimation;
         }
     }

    private static UInt128 ToUInt128(List<ControlPad.ButtonPosition> combo)
    {
        UInt128 result = 0;
        var idx = 1;
        foreach (var position in combo)
        {
            result |= (((UInt128)(int)position) << (9 * idx));
            idx++;
        }

        return result;
    }

    private List<HitBoxConfig> GetHitBoxes()
    {
        return _animations[CurrentAnimation].Current<HitBoxConfig>().ToList();
    }

    private readonly Queue<List<ControlPad.ButtonPosition>> _comboQueue = new();

    internal void AddCombo(List<ControlPad.ButtonPosition> combo)
    {
        _comboQueue.Enqueue(combo);
    }
}