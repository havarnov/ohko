using System;
using LDtk;
using LDtkTypes;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using nkast.Aether.Physics2D.Dynamics;

namespace Ohko.Core;

internal class LevelManager(LDtkFile lDtkFile, World physicsWorld)
{
    private LdtkRenderer renderer = null!;
    private LDtkWorld? world;
    public LDtkLevel Level { get; private set; } = null!;

    public int TileSize => world!.WorldGridWidth;

    /// <summary>Values of the "Collisions" IntGrid layer, as defined in ohko.ldtk.</summary>
    private enum CollisionTile
    {
        Floor = 1,
        Roof = 2,
        LeftWall = 3,
        RightWall = 4,
    }

    /// <summary>World-space Y of the top of the floor in the middle of the arena.</summary>
    public float FloorY { get; private set; }

    /// <summary>World-space X of the inside edge of the left wall.</summary>
    public float InnerLeft { get; private set; }

    /// <summary>World-space X of the inside edge of the right wall.</summary>
    public float InnerRight { get; private set; }

    public float CenterX => (InnerLeft + InnerRight) / 2f;

    public void Load(
        string levelName,
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        ContentManager content)
    {
        if (world is null)
        {
            world = lDtkFile.LoadWorld(Worlds.World.Iid)
                    ?? throw new InvalidOperationException();
        }

        Level = world.LoadLevel(levelName);

        var collisions = Level.GetIntGrid("Collisions");

        for (int i = 0; i < collisions.GridSize.X; i++)
        {
            for (int j = 0; j < collisions.GridSize.Y; j++)
            {
                var value = collisions.GetValueAt(i, j);
                if (value == 0)
                {
                    continue;
                }

                var wall = physicsWorld.CreateRectangle(
                        collisions.TileSize,
                        collisions.TileSize,
                        1f,
                        new nkast.Aether.Physics2D.Common.Vector2(collisions.WorldPosition.X, collisions.WorldPosition.Y)
                        + new nkast.Aether.Physics2D.Common.Vector2((i * collisions.TileSize) + (collisions.TileSize / 2f), (j * collisions.TileSize) + (collisions.TileSize / 2f)),
                        0f,
                        BodyType.Static);
                wall.FixedRotation = true;
                wall.FixtureList[0].Friction = 0f;
            }
        }

        MeasureArena(collisions);

        renderer = new LdtkRenderer(spriteBatch, content, lDtkFile);
        _ = renderer.PrerenderLevel(Level);
    }

    private void MeasureArena(LDtkIntGrid collisions)
    {
        var origin = collisions.WorldPosition.ToVector2();
        var tile = collisions.TileSize;
        var size = collisions.GridSize;

        int? leftWall = null;
        int? rightWall = null;
        var floorRow = size.Y;

        for (var i = 0; i < size.X; i++)
        {
            for (var j = 0; j < size.Y; j++)
            {
                switch ((CollisionTile)collisions.GetValueAt(i, j))
                {
                    case CollisionTile.LeftWall:
                        leftWall = Math.Max(leftWall ?? i, i);
                        break;
                    case CollisionTile.RightWall:
                        rightWall = Math.Min(rightWall ?? i, i);
                        break;
                }
            }
        }

        InnerLeft = origin.X + ((leftWall ?? -1) + 1) * tile;
        InnerRight = origin.X + (rightWall ?? size.X) * tile;

        var centerColumn = (int)((CenterX - origin.X) / tile);
        for (var j = 0; j < size.Y; j++)
        {
            if ((CollisionTile)collisions.GetValueAt(centerColumn, j) == CollisionTile.Floor)
            {
                floorRow = j;
                break;
            }
        }

        FloorY = origin.Y + floorRow * tile;
    }

    public void Draw(GraphicsDevice graphicsDevice, Camera camera)
    {
        graphicsDevice.Clear(Level._BgColor);
        renderer.RenderPrerenderedLevelX(Level, camera);
    }
}