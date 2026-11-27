using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TimePilot
{
    public sealed class GameRenderer : IDisposable
    {
        private readonly Font _hudLabelFont;
        private readonly Font _hudValueFont;
        private readonly Font _hudSmallFont;
        private readonly Font _titleFont;
        private readonly Font _subtitleFont;
        private readonly Font _bannerFont;
        private readonly Font _popupFont;
        private readonly StringFormat _centerFormat;
        private readonly StringFormat _rightFormat;

        public bool ShowScanlines { get; set; }

        public GameRenderer()
        {
            _hudLabelFont = new Font("Consolas", 10f, FontStyle.Bold);
            _hudValueFont = new Font("Consolas", 15f, FontStyle.Bold);
            _hudSmallFont = new Font("Consolas", 9.5f, FontStyle.Bold);
            _titleFont = new Font("Impact", 58f, FontStyle.Regular);
            _subtitleFont = new Font("Consolas", 14f, FontStyle.Bold);
            _bannerFont = new Font("Impact", 34f, FontStyle.Regular);
            _popupFont = new Font("Consolas", 12f, FontStyle.Bold);

            _centerFormat = new StringFormat();
            _centerFormat.Alignment = StringAlignment.Center;
            _centerFormat.LineAlignment = StringAlignment.Center;

            _rightFormat = new StringFormat();
            _rightFormat.Alignment = StringAlignment.Far;
            _rightFormat.LineAlignment = StringAlignment.Center;
        }

        public void Render(Graphics g, GameEngine engine, bool muted)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            EraConfig era = engine.CurrentEra;

            // Apply screen shake only to the playfield
            GraphicsState playState = g.Save();
            if (engine.ScreenShake > 0.2f)
            {
                float sx = (float)(Math.Sin(engine.GameTime * 68f) * engine.ScreenShake);
                float sy = (float)(Math.Cos(engine.GameTime * 54f) * engine.ScreenShake);
                g.TranslateTransform(sx, sy);
            }

            DrawSkyBackground(g, era, engine);
            DrawBackdrops(g, era, engine, 0);
            DrawBackdrops(g, era, engine, 1);

            if (engine.Phase == GamePhase.Warping)
            {
                DrawWarpTunnel(g, engine);
            }

            DrawParachutists(g, engine);
            DrawEnemies(g, engine);
            DrawEnemyProjectiles(g, engine);
            DrawPlayerBullets(g, engine);

            if (engine.Phase != GamePhase.Title && engine.Player.IsAlive)
            {
                DrawPlayer(g, engine);
            }

            DrawParticles(g, engine);
            DrawBackdrops(g, era, engine, 2);
            DrawFloatingTexts(g, engine);

            if (engine.Phase == GamePhase.Playing)
            {
                DrawEdgeRadarIndicators(g, engine);
            }

            g.Restore(playState);

            // HUD & Overlays (unshaken)
            if (engine.Phase == GamePhase.Title)
            {
                DrawTitleOverlay(g, engine);
            }
            else
            {
                DrawHud(g, engine, muted);

                if (engine.Phase == GamePhase.StageIntro)
                {
                    DrawStageIntroOverlay(g, engine);
                }
                else if (engine.Phase == GamePhase.Warping)
                {
                    DrawWarpBanner(g, engine);
                }
                else if (engine.Phase == GamePhase.GameOver)
                {
                    DrawGameOverOverlay(g, engine);
                }
                else if (engine.Paused)
                {
                    DrawPauseOverlay(g);
                }
                else if (engine.BossWarningTimer > 0f)
                {
                    DrawBossWarningBanner(g, engine);
                }
            }

            if (ShowScanlines)
            {
                DrawScanlines(g);
            }
        }

        private void DrawSkyBackground(Graphics g, EraConfig era, GameEngine engine)
        {
            RectangleF rect = new RectangleF(0, 0, GameEngine.LogicalWidth, GameEngine.LogicalHeight);
            using (LinearGradientBrush skyBrush = new LinearGradientBrush(rect, era.SkyTop, era.SkyBottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(skyBrush, rect);
            }
        }

        private void DrawBackdrops(Graphics g, EraConfig era, GameEngine engine, int layer)
        {
            Color col = layer == 0 ? era.CloudFar : (layer == 1 ? era.CloudMid : era.CloudNear);

            for (int i = 0; i < engine.Backdrops.Count; i++)
            {
                BackdropObject obj = engine.Backdrops[i];
                if (obj.Layer != layer) continue;

                if (era.IsSpace)
                {
                    if (layer == 0)
                    {
                        float twinkle = 0.65f + 0.35f * (float)Math.Sin(engine.GameTime * 4f + i);
                        int alpha = (int)(220 * twinkle);
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, 235, 245, 255)))
                        {
                            g.FillEllipse(b, obj.X - obj.Size * 0.5f, obj.Y - obj.Size * 0.5f, obj.Size, obj.Size);
                        }
                    }
                    else
                    {
                        DrawAsteroid(g, obj, col);
                    }
                }
                else
                {
                    DrawCloud(g, obj, col);
                }
            }
        }

        private void DrawCloud(Graphics g, BackdropObject obj, Color col)
        {
            float s = obj.Size;
            // Blend cloud tint against opaque base so overlapping puffs look like one cohesive fluffy cloud
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(obj.X - s * 0.45f, obj.Y - s * 0.22f, s * 0.90f, s * 0.46f);
                path.AddEllipse(obj.X - s * 0.28f, obj.Y - s * 0.38f, s * 0.52f, s * 0.48f);
                path.AddEllipse(obj.X + s * 0.02f, obj.Y - s * 0.32f, s * 0.46f, s * 0.42f);
                path.FillMode = FillMode.Winding;
                using (SolidBrush brush = new SolidBrush(col))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        private void DrawAsteroid(Graphics g, BackdropObject obj, Color col)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(obj.X, obj.Y);
            g.RotateTransform(obj.Rotation * 57.2958f);

            float r = obj.Size * 0.5f;
            PointF[] pts = new PointF[]
            {
                new PointF(r * 0.95f, -r * 0.2f),
                new PointF(r * 0.55f, r * 0.85f),
                new PointF(-r * 0.35f, r * 0.95f),
                new PointF(-r * 0.95f, r * 0.25f),
                new PointF(-r * 0.65f, -r * 0.78f),
                new PointF(r * 0.28f, -r * 0.92f)
            };

            Color fill = Color.FromArgb((int)col.A, 78, 84, 112);
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen p = new Pen(Color.FromArgb(140, 155, 168, 210), 1.5f))
            {
                g.FillPolygon(b, pts);
                g.DrawPolygon(p, pts);
            }
            g.Restore(st);
        }

        private void DrawPlayer(Graphics g, GameEngine engine)
        {
            PlayerState p = engine.Player;
            if (p.InvulnTimer > 0f && ((int)(engine.GameTime * 18f) % 2 == 0))
            {
                // Draw subtle shield aura even on blink frame
                using (Pen aura = new Pen(Color.FromArgb(140, 120, 245, 255), 2f))
                {
                    g.DrawEllipse(aura, GameEngine.PlayCenterX - 24f, GameEngine.PlayCenterY - 24f, 48f, 48f);
                }
                return;
            }

            GraphicsState st = g.Save();
            g.TranslateTransform(GameEngine.PlayCenterX, GameEngine.PlayCenterY);
            g.RotateTransform(p.Angle * 57.2958f);

            // Afterburner flame
            float flameLen = 11f + (float)Math.Sin(p.ThrustAnim) * 4.5f;
            PointF[] outerFlame = new PointF[]
            {
                new PointF(-12f, -4.5f),
                new PointF(-12f - flameLen, 0f),
                new PointF(-12f, 4.5f)
            };
            PointF[] innerFlame = new PointF[]
            {
                new PointF(-12f, -2.4f),
                new PointF(-12f - flameLen * 0.6f, 0f),
                new PointF(-12f, 2.4f)
            };
            using (SolidBrush b1 = new SolidBrush(Color.FromArgb(240, 255, 130, 30)))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(255, 255, 248, 170)))
            {
                g.FillPolygon(b1, outerFlame);
                g.FillPolygon(b2, innerFlame);
            }

            // Swept futuristic Konami Time Pilot fighter
            PointF[] wings = new PointF[]
            {
                new PointF(19f, 0f),
                new PointF(2f, -5f),
                new PointF(-9f, -18f),
                new PointF(-15f, -15f),
                new PointF(-10f, -4f),
                new PointF(-14f, 0f),
                new PointF(-10f, 4f),
                new PointF(-15f, 15f),
                new PointF(-9f, 18f),
                new PointF(2f, 5f)
            };

            using (SolidBrush hull = new SolidBrush(Color.FromArgb(245, 248, 255)))
            using (Pen outline = new Pen(Color.FromArgb(30, 50, 90), 1.6f))
            {
                g.FillPolygon(hull, wings);
                g.DrawPolygon(outline, wings);
            }

            // Red wingtip accent stripes
            using (SolidBrush red = new SolidBrush(Color.FromArgb(235, 58, 66)))
            {
                g.FillPolygon(red, new PointF[] { new PointF(-6f, -14f), new PointF(-12f, -15f), new PointF(-10f, -9f), new PointF(-5f, -9f) });
                g.FillPolygon(red, new PointF[] { new PointF(-6f, 14f), new PointF(-12f, 15f), new PointF(-10f, 9f), new PointF(-5f, 9f) });
            }

            // Cockpit canopy
            using (SolidBrush canopy = new SolidBrush(Color.FromArgb(40, 215, 255)))
            {
                g.FillEllipse(canopy, 0f, -3.5f, 11f, 7f);
            }

            if (p.InvulnTimer > 0f)
            {
                using (Pen shield = new Pen(Color.FromArgb(165, 95, 245, 255), 2f))
                {
                    g.DrawEllipse(shield, -24f, -24f, 48f, 48f);
                }
            }

            g.Restore(st);
        }

        private void DrawPlayerBullets(Graphics g, GameEngine engine)
        {
            for (int i = 0; i < engine.PlayerBullets.Count; i++)
            {
                PlayerBullet b = engine.PlayerBullets[i];
                float dx = (float)Math.Cos(b.Angle) * 12f;
                float dy = (float)Math.Sin(b.Angle) * 12f;

                using (Pen glow = new Pen(Color.FromArgb(130, 255, 225, 60), 5.5f))
                using (Pen core = new Pen(Color.White, 2.5f))
                {
                    glow.StartCap = LineCap.Round;
                    glow.EndCap = LineCap.Round;
                    core.StartCap = LineCap.Round;
                    core.EndCap = LineCap.Round;
                    g.DrawLine(glow, b.X - dx, b.Y - dy, b.X + dx * 0.4f, b.Y + dy * 0.4f);
                    g.DrawLine(core, b.X - dx * 0.7f, b.Y - dy * 0.7f, b.X + dx * 0.4f, b.Y + dy * 0.4f);
                }
            }
        }

        private void DrawEnemies(Graphics g, GameEngine engine)
        {
            for (int i = 0; i < engine.Enemies.Count; i++)
            {
                Enemy e = engine.Enemies[i];
                if (!e.Alive) continue;

                GraphicsState st = g.Save();
                g.TranslateTransform(e.X, e.Y);
                if (e.Era != EraType.Era2001)
                {
                    g.RotateTransform(e.Angle * 57.2958f);
                }

                bool flash = e.HitFlash > 0f;

                if (e.Kind == EnemyKind.Boss)
                {
                    DrawBossCraft(g, e, flash);
                }
                else if (e.Kind == EnemyKind.SupplyPlane)
                {
                    DrawSupplyPlane(g, e, flash);
                }
                else
                {
                    bool isForm = e.Kind == EnemyKind.Formation;
                    switch (e.Era)
                    {
                        case EraType.Era1910: DrawBiplane(g, e, isForm, flash); break;
                        case EraType.Era1940: DrawMonoplane(g, e, isForm, flash); break;
                        case EraType.Era1970: DrawHelicopter(g, e, isForm, flash); break;
                        case EraType.Era1982: DrawJet(g, e, isForm, flash); break;
                        case EraType.Era2001: DrawUfo(g, e, isForm, flash); break;
                    }
                }

                g.Restore(st);
            }
        }

        private void DrawBiplane(Graphics g, Enemy e, bool isForm, bool flash)
        {
            Color wingCol = flash ? Color.White : (isForm ? Color.FromArgb(245, 72, 62) : Color.FromArgb(228, 178, 96));
            Color bodyCol = flash ? Color.White : (isForm ? Color.Gold : Color.FromArgb(164, 58, 46));

            using (SolidBrush body = new SolidBrush(bodyCol))
            using (SolidBrush wing = new SolidBrush(wingCol))
            using (Pen line = new Pen(Color.FromArgb(65, 35, 20), 1.4f))
            {
                // Fuselage
                g.FillRectangle(body, -15f, -3.5f, 27f, 7f);
                // Tailplane
                g.FillRectangle(wing, -16f, -7.5f, 5f, 15f);
                // Biplane double stacked wing look
                g.FillRectangle(wing, -2f, -16f, 10f, 32f);
                g.DrawRectangle(line, -2f, -16f, 10f, 32f);
                g.DrawLine(line, 3f, -16f, 3f, 16f);
                // Spinning propeller
                float prop = 4f + Math.Abs((float)Math.Sin(e.AnimPhase * 2f)) * 7f;
                using (Pen propPen = new Pen(Color.LightGray, 2f))
                {
                    g.DrawLine(propPen, 13f, -prop, 13f, prop);
                }
            }
        }

        private void DrawMonoplane(Graphics g, Enemy e, bool isForm, bool flash)
        {
            Color mainCol = flash ? Color.White : (isForm ? Color.FromArgb(240, 68, 56) : Color.FromArgb(196, 208, 186));
            Color trimCol = flash ? Color.White : (isForm ? Color.Gold : Color.FromArgb(64, 96, 62));

            using (SolidBrush main = new SolidBrush(mainCol))
            using (SolidBrush trim = new SolidBrush(trimCol))
            using (Pen outline = new Pen(Color.FromArgb(35, 48, 38), 1.4f))
            {
                PointF[] wing = new PointF[]
                {
                    new PointF(6f, -17f), new PointF(-1f, -17f),
                    new PointF(-5f, -4f), new PointF(-5f, 4f),
                    new PointF(-1f, 17f), new PointF(6f, 17f),
                    new PointF(8f, 4f), new PointF(8f, -4f)
                };
                g.FillPolygon(main, wing);
                g.DrawPolygon(outline, wing);
                g.FillEllipse(trim, -16f, -4f, 31f, 8f);
                g.FillRectangle(main, -16f, -8f, 4.5f, 16f);

                // Wing roundels
                using (SolidBrush roundel = new SolidBrush(Color.Crimson))
                {
                    g.FillEllipse(roundel, 0f, -13f, 4.5f, 4.5f);
                    g.FillEllipse(roundel, 0f, 8.5f, 4.5f, 4.5f);
                }
                float prop = 4f + Math.Abs((float)Math.Sin(e.AnimPhase * 2.2f)) * 6.5f;
                using (Pen pp = new Pen(Color.WhiteSmoke, 2f))
                {
                    g.DrawLine(pp, 16f, -prop, 16f, prop);
                }
            }
        }

        private void DrawHelicopter(Graphics g, Enemy e, bool isForm, bool flash)
        {
            Color hullCol = flash ? Color.White : (isForm ? Color.FromArgb(245, 190, 48) : Color.FromArgb(118, 142, 112));
            Color darkCol = flash ? Color.White : Color.FromArgb(42, 54, 48);

            using (SolidBrush hull = new SolidBrush(hullCol))
            using (SolidBrush dark = new SolidBrush(darkCol))
            using (Pen pen = new Pen(Color.FromArgb(28, 36, 32), 1.4f))
            {
                // Tail boom
                g.FillRectangle(hull, -20f, -2.5f, 16f, 5f);
                g.FillRectangle(dark, -21f, -6.5f, 3.5f, 13f);
                // Main fuselage
                g.FillEllipse(hull, -8f, -7.5f, 22f, 15f);
                g.DrawEllipse(pen, -8f, -7.5f, 22f, 15f);
                // Glass cockpit
                using (SolidBrush glass = new SolidBrush(Color.SkyBlue))
                {
                    g.FillEllipse(glass, 4f, -4.5f, 8f, 9f);
                }
            }

            // Spinning 4-blade rotor
            float rot = e.AnimPhase * 3.5f;
            using (Pen rotor = new Pen(Color.FromArgb(210, 235, 245, 255), 2f))
            {
                for (int b = 0; b < 2; b++)
                {
                    float a = rot + b * (float)(Math.PI * 0.5);
                    float rx = (float)Math.Cos(a) * 18f;
                    float ry = (float)Math.Sin(a) * 18f;
                    g.DrawLine(rotor, -rx, -ry, rx, ry);
                }
            }
        }

        private void DrawJet(Graphics g, Enemy e, bool isForm, bool flash)
        {
            Color hullCol = flash ? Color.White : (isForm ? Color.Gold : Color.FromArgb(215, 225, 240));
            Color accent = flash ? Color.White : (isForm ? Color.Crimson : Color.FromArgb(215, 58, 86));

            // Afterburner
            using (SolidBrush flame = new SolidBrush(Color.Orange))
            {
                g.FillEllipse(flame, -21f, -3f, 8f, 6f);
            }

            PointF[] jet = new PointF[]
            {
                new PointF(18f, 0f),
                new PointF(3f, -4f),
                new PointF(-8f, -17f),
                new PointF(-13f, -15f),
                new PointF(-9f, -4f),
                new PointF(-16f, -7f),
                new PointF(-16f, 7f),
                new PointF(-9f, 4f),
                new PointF(-13f, 15f),
                new PointF(-8f, 17f),
                new PointF(3f, 4f)
            };

            using (SolidBrush b = new SolidBrush(hullCol))
            using (SolidBrush acc = new SolidBrush(accent))
            using (Pen outline = new Pen(Color.FromArgb(30, 34, 52), 1.4f))
            {
                g.FillPolygon(b, jet);
                g.DrawPolygon(outline, jet);
                g.FillRectangle(acc, -6f, -3f, 10f, 6f);
            }
        }

        private void DrawUfo(Graphics g, Enemy e, bool isForm, bool flash)
        {
            Color rimCol = flash ? Color.White : (isForm ? Color.Gold : Color.FromArgb(148, 224, 245));
            Color domeCol = flash ? Color.White : (isForm ? Color.OrangeRed : Color.FromArgb(100, 255, 186));

            using (SolidBrush rim = new SolidBrush(rimCol))
            using (SolidBrush dome = new SolidBrush(domeCol))
            using (Pen glow = new Pen(Color.FromArgb(160, 110, 255, 220), 2f))
            {
                g.FillEllipse(rim, -17f, -17f, 34f, 34f);
                g.DrawEllipse(glow, -17f, -17f, 34f, 34f);
                g.FillEllipse(dome, -8f, -8f, 16f, 16f);
            }

            // Orbiting rim lights
            for (int k = 0; k < 6; k++)
            {
                float ang = e.AnimPhase * 0.45f + (float)(k * Math.PI / 3.0);
                float lx = (float)Math.Cos(ang) * 12.5f;
                float ly = (float)Math.Sin(ang) * 12.5f;
                Color lc = (k % 2 == 0) ? Color.Magenta : Color.Yellow;
                using (SolidBrush lb = new SolidBrush(lc))
                {
                    g.FillEllipse(lb, lx - 2.2f, ly - 2.2f, 4.4f, 4.4f);
                }
            }
        }

        private void DrawSupplyPlane(Graphics g, Enemy e, bool flash)
        {
            Color bodyCol = flash ? Color.White : Color.FromArgb(238, 62, 48);
            Color wingCol = flash ? Color.White : Color.FromArgb(255, 214, 52);

            using (SolidBrush body = new SolidBrush(bodyCol))
            using (SolidBrush wing = new SolidBrush(wingCol))
            using (Pen outline = new Pen(Color.FromArgb(60, 24, 14), 1.6f))
            {
                g.FillRectangle(wing, -6f, -26f, 13f, 52f);
                g.DrawRectangle(outline, -6f, -26f, 13f, 52f);
                g.FillEllipse(body, -24f, -6.5f, 48f, 13f);
                g.DrawEllipse(outline, -24f, -6.5f, 48f, 13f);
                g.FillRectangle(wing, -24f, -12f, 6f, 24f);
            }
        }

        private void DrawBossCraft(Graphics g, Enemy boss, bool flash)
        {
            Color primary;
            Color secondary;

            if (boss.Era == EraType.Era1910)
            {
                // Giant Zeppelin Blimp
                primary = flash ? Color.White : Color.FromArgb(214, 218, 224);
                secondary = flash ? Color.White : Color.FromArgb(196, 52, 48);
                using (SolidBrush hull = new SolidBrush(primary))
                using (SolidBrush fin = new SolidBrush(secondary))
                using (Pen rib = new Pen(Color.FromArgb(110, 118, 132), 2f))
                {
                    g.FillPolygon(fin, new PointF[] { new PointF(-28f, -12f), new PointF(-46f, -26f), new PointF(-44f, -6f) });
                    g.FillPolygon(fin, new PointF[] { new PointF(-28f, 12f), new PointF(-46f, 26f), new PointF(-44f, 6f) });
                    g.FillEllipse(hull, -44f, -22f, 88f, 44f);
                    g.DrawEllipse(rib, -44f, -22f, 88f, 44f);
                    g.DrawLine(rib, -40f, 0f, 40f, 0f);
                    g.DrawLine(rib, -32f, -12f, 32f, -12f);
                    g.DrawLine(rib, -32f, 12f, 32f, 12f);
                    g.FillRectangle(fin, -10f, -6f, 22f, 12f);
                }
            }
            else if (boss.Era == EraType.Era1940)
            {
                // B-25 Heavy Bomber
                primary = flash ? Color.White : Color.FromArgb(118, 146, 102);
                secondary = flash ? Color.White : Color.FromArgb(228, 198, 72);
                using (SolidBrush hull = new SolidBrush(primary))
                using (SolidBrush trim = new SolidBrush(secondary))
                using (Pen outline = new Pen(Color.FromArgb(38, 48, 34), 2f))
                {
                    g.FillRectangle(hull, -10f, -44f, 20f, 88f);
                    g.DrawRectangle(outline, -10f, -44f, 20f, 88f);
                    g.FillEllipse(hull, -38f, -9f, 76f, 18f);
                    g.DrawEllipse(outline, -38f, -9f, 76f, 18f);
                    g.FillRectangle(hull, -40f, -18f, 8f, 36f);
                    // Twin engine pods
                    g.FillRectangle(trim, 6f, -22f, 12f, 7f);
                    g.FillRectangle(trim, 6f, 15f, 12f, 7f);
                    // Turret dome
                    g.FillEllipse(trim, -6f, -5f, 12f, 10f);
                }
            }
            else if (boss.Era == EraType.Era1970)
            {
                // CH-47 Chinook Twin-Rotor Gunship
                primary = flash ? Color.White : Color.FromArgb(92, 114, 96);
                secondary = flash ? Color.White : Color.FromArgb(245, 188, 52);
                using (SolidBrush hull = new SolidBrush(primary))
                using (SolidBrush trim = new SolidBrush(secondary))
                using (Pen outline = new Pen(Color.FromArgb(30, 38, 34), 2f))
                {
                    g.FillRectangle(hull, -36f, -14f, 72f, 28f);
                    g.DrawRectangle(outline, -36f, -14f, 72f, 28f);
                    g.FillEllipse(trim, 24f, -11f, 16f, 22f);
                }
                // Front & Rear counter-rotating rotors
                using (Pen rotor = new Pen(Color.FromArgb(220, 235, 245, 255), 2.5f))
                {
                    float[] cx = new float[] { -22f, 22f };
                    for (int r = 0; r < 2; r++)
                    {
                        float dir = r == 0 ? 1f : -1f;
                        for (int b = 0; b < 3; b++)
                        {
                            float a = boss.AnimPhase * 2.6f * dir + (float)(b * Math.PI * 2.0 / 3.0);
                            g.DrawLine(rotor, cx[r], 0f, cx[r] + (float)Math.Cos(a) * 28f, (float)Math.Sin(a) * 28f);
                        }
                    }
                }
            }
            else if (boss.Era == EraType.Era1982)
            {
                // B-52 Stratofortress
                primary = flash ? Color.White : Color.FromArgb(182, 194, 212);
                secondary = flash ? Color.White : Color.FromArgb(225, 62, 92);
                using (SolidBrush hull = new SolidBrush(primary))
                using (SolidBrush trim = new SolidBrush(secondary))
                using (Pen outline = new Pen(Color.FromArgb(36, 42, 62), 2f))
                {
                    PointF[] wings = new PointF[]
                    {
                        new PointF(14f, -6f), new PointF(-14f, -48f), new PointF(-24f, -44f),
                        new PointF(-6f, -6f), new PointF(-6f, 6f),
                        new PointF(-24f, 44f), new PointF(-14f, 48f), new PointF(14f, 6f)
                    };
                    g.FillPolygon(hull, wings);
                    g.DrawPolygon(outline, wings);
                    g.FillEllipse(hull, -44f, -7.5f, 88f, 15f);
                    g.DrawEllipse(outline, -44f, -7.5f, 88f, 15f);
                    g.FillPolygon(trim, new PointF[] { new PointF(-32f, -4f), new PointF(-44f, -20f), new PointF(-44f, 20f), new PointF(-32f, 4f) });
                    // Engine pods
                    g.FillRectangle(trim, -2f, -24f, 10f, 5f);
                    g.FillRectangle(trim, -2f, 19f, 10f, 5f);
                    g.FillRectangle(trim, -12f, -37f, 9f, 5f);
                    g.FillRectangle(trim, -12f, 32f, 9f, 5f);
                }
            }
            else
            {
                // 2001 Alien Mothership
                primary = flash ? Color.White : Color.FromArgb(132, 92, 230);
                secondary = flash ? Color.White : Color.FromArgb(92, 255, 196);
                using (SolidBrush outer = new SolidBrush(primary))
                using (SolidBrush core = new SolidBrush(secondary))
                using (Pen ringPen = new Pen(Color.FromArgb(220, 120, 255, 225), 3f))
                {
                    g.FillEllipse(outer, -42f, -42f, 84f, 84f);
                    g.DrawEllipse(ringPen, -42f, -42f, 84f, 84f);
                    g.DrawEllipse(ringPen, -28f, -28f, 56f, 56f);
                    float pulse = 13f + (float)Math.Sin(boss.AnimPhase * 0.6f) * 3.5f;
                    g.FillEllipse(core, -pulse, -pulse, pulse * 2f, pulse * 2f);
                }
                for (int k = 0; k < 8; k++)
                {
                    float ang = boss.AnimPhase * 0.25f + (float)(k * Math.PI / 4.0);
                    float lx = (float)Math.Cos(ang) * 34f;
                    float ly = (float)Math.Sin(ang) * 34f;
                    using (SolidBrush lb = new SolidBrush(k % 2 == 0 ? Color.Yellow : Color.DeepPink))
                    {
                        g.FillEllipse(lb, lx - 4f, ly - 4f, 8f, 8f);
                    }
                }
            }
        }

        private void DrawEnemyProjectiles(Graphics g, GameEngine engine)
        {
            for (int i = 0; i < engine.EnemyProjectiles.Count; i++)
            {
                EnemyProjectile p = engine.EnemyProjectiles[i];

                if (p.Kind == ProjectileKind.Bomb)
                {
                    GraphicsState st = g.Save();
                    g.TranslateTransform(p.X, p.Y);
                    g.RotateTransform(p.Angle * 57.2958f);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(45, 45, 52)))
                    using (SolidBrush tip = new SolidBrush(Color.OrangeRed))
                    {
                        g.FillEllipse(b, -8f, -5f, 16f, 10f);
                        g.FillRectangle(tip, -10f, -6f, 4f, 12f);
                    }
                    g.Restore(st);
                }
                else if (p.Kind == ProjectileKind.HomingMissile)
                {
                    GraphicsState st = g.Save();
                    g.TranslateTransform(p.X, p.Y);
                    g.RotateTransform(p.Angle * 57.2958f);
                    using (SolidBrush flame = new SolidBrush(Color.Orange))
                    using (SolidBrush body = new SolidBrush(Color.White))
                    using (SolidBrush nose = new SolidBrush(Color.Red))
                    {
                        g.FillEllipse(flame, -14f, -3f, 8f, 6f);
                        g.FillRectangle(body, -8f, -3f, 14f, 6f);
                        g.FillPolygon(nose, new PointF[] { new PointF(6f, -3.5f), new PointF(12f, 0f), new PointF(6f, 3.5f) });
                    }
                    g.Restore(st);
                }
                else if (p.Kind == ProjectileKind.PlasmaOrb)
                {
                    float r = p.Radius + (float)Math.Sin(p.AnimPhase) * 1.6f;
                    using (SolidBrush outer = new SolidBrush(Color.FromArgb(160, 255, 70, 220)))
                    using (SolidBrush core = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(outer, p.X - r, p.Y - r, r * 2f, r * 2f);
                        g.FillEllipse(core, p.X - r * 0.45f, p.Y - r * 0.45f, r * 0.9f, r * 0.9f);
                    }
                }
                else
                {
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(190, 255, 92, 60)))
                    using (SolidBrush core = new SolidBrush(Color.Yellow))
                    {
                        g.FillEllipse(glow, p.X - 6f, p.Y - 6f, 12f, 12f);
                        g.FillEllipse(core, p.X - 3f, p.Y - 3f, 6f, 6f);
                    }
                }
            }
        }

        private void DrawParachutists(Graphics g, GameEngine engine)
        {
            for (int i = 0; i < engine.Parachutists.Count; i++)
            {
                Parachutist p = engine.Parachutists[i];
                float swayDeg = (float)Math.Sin(p.SwayPhase) * 14f;

                GraphicsState st = g.Save();
                g.TranslateTransform(p.X, p.Y);
                g.RotateTransform(swayDeg);

                // Subtle golden halo so player notices friendly pilot immediately
                using (Pen halo = new Pen(Color.FromArgb(120, 255, 224, 90), 2f))
                {
                    g.DrawEllipse(halo, -20f, -24f, 40f, 44f);
                }

                // Canopy
                using (SolidBrush white = new SolidBrush(Color.White))
                using (SolidBrush red = new SolidBrush(Color.FromArgb(240, 66, 66)))
                using (Pen cord = new Pen(Color.LightGray, 1.2f))
                {
                    g.FillPie(white, -16f, -22f, 32f, 24f, 180f, 180f);
                    g.FillPie(red, -16f, -22f, 32f, 24f, 225f, 90f);
                    g.DrawLine(cord, -13f, -10f, -2f, 4f);
                    g.DrawLine(cord, 13f, -10f, 2f, 4f);
                    g.DrawLine(cord, 0f, -10f, 0f, 4f);
                }

                // Pilot figure
                using (SolidBrush pilot = new SolidBrush(Color.Gold))
                using (Pen limbs = new Pen(Color.Gold, 2.2f))
                {
                    g.FillEllipse(pilot, -3.5f, 3f, 7f, 7f);
                    g.DrawLine(limbs, 0f, 10f, 0f, 17f);
                    g.DrawLine(limbs, -6f, 11f, 6f, 11f);
                    g.DrawLine(limbs, 0f, 17f, -4f, 22f);
                    g.DrawLine(limbs, 0f, 17f, 4f, 22f);
                }

                g.Restore(st);
            }
        }

        private void DrawParticles(Graphics g, GameEngine engine)
        {
            for (int i = 0; i < engine.Particles.Count; i++)
            {
                Particle p = engine.Particles[i];
                float alphaRatio = Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife));
                int alpha = (int)(alphaRatio * 255);

                if (p.IsRing)
                {
                    using (Pen pen = new Pen(Color.FromArgb(alpha, p.Color), 3.5f * alphaRatio + 1f))
                    {
                        g.DrawEllipse(pen, p.X - p.Size * 0.5f, p.Y - p.Size * 0.5f, p.Size, p.Size);
                    }
                }
                else
                {
                    float s = p.Size * (0.4f + 0.6f * alphaRatio);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, p.Color)))
                    {
                        g.FillEllipse(b, p.X - s * 0.5f, p.Y - s * 0.5f, s, s);
                    }
                }
            }
        }

        private void DrawFloatingTexts(Graphics g, GameEngine engine)
        {
            for (int i = 0; i < engine.FloatingTexts.Count; i++)
            {
                FloatingText ft = engine.FloatingTexts[i];
                float alphaRatio = Math.Max(0f, Math.Min(1f, ft.Life / ft.MaxLife));
                int alpha = (int)(alphaRatio * 255);

                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(alpha, ft.Color)))
                {
                    g.DrawString(ft.Text, _popupFont, shadow, ft.X + 1.5f, ft.Y + 1.5f, _centerFormat);
                    g.DrawString(ft.Text, _popupFont, brush, ft.X, ft.Y, _centerFormat);
                }
            }
        }

        private void DrawEdgeRadarIndicators(Graphics g, GameEngine engine)
        {
            if (engine.BossActive)
            {
                DrawDirectionalBlip(g, engine.CurrentBoss.X, engine.CurrentBoss.Y, Color.FromArgb(255, 68, 68), "BOSS", engine.GameTime);
            }

            for (int i = 0; i < engine.Parachutists.Count; i++)
            {
                DrawDirectionalBlip(g, engine.Parachutists[i].X, engine.Parachutists[i].Y, Color.Gold, "PILOT", engine.GameTime);
            }
        }

        private void DrawDirectionalBlip(Graphics g, float targetX, float targetY, Color color, string label, float time)
        {
            if (targetX >= 28f && targetX <= GameEngine.LogicalWidth - 28f &&
                targetY >= GameEngine.HudTopHeight + 24f && targetY <= GameEngine.LogicalHeight - GameEngine.HudBottomHeight - 24f)
            {
                return; // Already visible on screen
            }

            float ang = (float)Math.Atan2(targetY - GameEngine.PlayCenterY, targetX - GameEngine.PlayCenterX);
            float cos = (float)Math.Cos(ang);
            float sin = (float)Math.Sin(ang);

            float rx = GameEngine.LogicalWidth * 0.5f - 34f;
            float ry = (GameEngine.LogicalHeight - GameEngine.HudTopHeight - GameEngine.HudBottomHeight) * 0.5f - 28f;
            float tX = Math.Abs(cos) > 0.001f ? rx / Math.Abs(cos) : 9999f;
            float tY = Math.Abs(sin) > 0.001f ? ry / Math.Abs(sin) : 9999f;
            float t = Math.Min(tX, tY);

            float ix = GameEngine.PlayCenterX + cos * t;
            float iy = GameEngine.PlayCenterY + sin * t;

            float pulse = 0.65f + 0.35f * (float)Math.Sin(time * 12f);
            Color c = Color.FromArgb((int)(255 * pulse), color);

            GraphicsState st = g.Save();
            g.TranslateTransform(ix, iy);
            g.RotateTransform(ang * 57.2958f);
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillPolygon(b, new PointF[] { new PointF(10f, 0f), new PointF(-7f, -7f), new PointF(-4f, 0f), new PointF(-7f, 7f) });
            }
            g.Restore(st);

            using (SolidBrush tb = new SolidBrush(c))
            {
                g.DrawString(label, _hudSmallFont, tb, ix - cos * 22f, iy - sin * 18f, _centerFormat);
            }
        }

        private void DrawWarpTunnel(Graphics g, GameEngine engine)
        {
            float progress = 1f - Math.Max(0f, engine.PhaseTimer / 2.5f);
            Color[] palette = new Color[] { Color.Cyan, Color.DeepSkyBlue, Color.Magenta, Color.Gold, Color.LimeGreen };

            for (int i = 0; i < 10; i++)
            {
                float r = ((progress * 900f + i * 95f) % 900f);
                int alpha = (int)((1f - r / 900f) * 200f);
                if (alpha < 10) continue;
                using (Pen p = new Pen(Color.FromArgb(alpha, palette[i % palette.Length]), 4f))
                {
                    g.DrawEllipse(p, GameEngine.PlayCenterX - r * 0.5f, GameEngine.PlayCenterY - r * 0.5f, r, r);
                }
            }

            // Radial speed lines
            using (Pen streak = new Pen(Color.FromArgb(140, 255, 255, 255), 2f))
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = (float)(i * Math.PI * 2.0 / 24.0) + progress * 1.4f;
                    float r1 = 60f + ((progress * 500f + i * 37f) % 240f);
                    float r2 = r1 + 120f;
                    g.DrawLine(streak,
                        GameEngine.PlayCenterX + (float)Math.Cos(a) * r1,
                        GameEngine.PlayCenterY + (float)Math.Sin(a) * r1,
                        GameEngine.PlayCenterX + (float)Math.Cos(a) * r2,
                        GameEngine.PlayCenterY + (float)Math.Sin(a) * r2);
                }
            }
        }

        private void DrawHud(Graphics g, GameEngine engine, bool muted)
        {
            // Top bar
            using (SolidBrush barBg = new SolidBrush(Color.FromArgb(228, 10, 14, 28)))
            using (Pen border = new Pen(Color.FromArgb(180, engine.CurrentEra.AccentColor), 2f))
            {
                g.FillRectangle(barBg, 0f, 0f, GameEngine.LogicalWidth, GameEngine.HudTopHeight);
                g.DrawLine(border, 0f, GameEngine.HudTopHeight, GameEngine.LogicalWidth, GameEngine.HudTopHeight);
            }

            using (SolidBrush cyan = new SolidBrush(Color.Cyan))
            using (SolidBrush gold = new SolidBrush(Color.Gold))
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush accent = new SolidBrush(engine.CurrentEra.AccentColor))
            {
                // 1UP Score
                g.DrawString("1UP", _hudLabelFont, cyan, 18f, 7f);
                g.DrawString(engine.Score.ToString("D7"), _hudValueFont, white, 16f, 24f);

                // High Score
                g.DrawString("HIGH SCORE", _hudLabelFont, gold, 188f, 7f);
                g.DrawString(engine.HighScore.ToString("D7"), _hudValueFont, gold, 186f, 24f);

                // Center Era Year & Loop
                string eraHeader = string.Format("A.D. {0}  |  LOOP {1}", engine.CurrentEra.Year, engine.LoopCount);
                g.DrawString(eraHeader, _hudValueFont, accent, GameEngine.LogicalWidth * 0.5f, 18f, _centerFormat);

                // Quota bar or Boss HP bar
                float barW = 260f;
                float barH = 15f;
                float barX = GameEngine.LogicalWidth * 0.5f - barW * 0.5f;
                float barY = 36f;
                using (SolidBrush track = new SolidBrush(Color.FromArgb(65, 255, 255, 255)))
                {
                    g.FillRectangle(track, barX, barY, barW, barH);
                }

                if (engine.BossActive)
                {
                    float hpRatio = Math.Max(0f, (float)engine.CurrentBoss.Hp / engine.CurrentBoss.MaxHp);
                    using (SolidBrush hpFill = new SolidBrush(Color.FromArgb(245, 62, 68)))
                    {
                        g.FillRectangle(hpFill, barX, barY, barW * hpRatio, barH);
                    }
                    g.DrawString(engine.CurrentEra.BossName, _hudSmallFont, white, GameEngine.LogicalWidth * 0.5f, barY + barH * 0.5f, _centerFormat);
                }
                else
                {
                    int rem = Math.Max(0, engine.EraQuota - engine.EnemiesDestroyedInEra);
                    float ratio = Math.Min(1f, (float)engine.EnemiesDestroyedInEra / Math.Max(1, engine.EraQuota));
                    using (SolidBrush progFill = new SolidBrush(engine.CurrentEra.AccentColor))
                    {
                        g.FillRectangle(progFill, barX, barY, barW * ratio, barH);
                    }
                    g.DrawString(string.Format("HOSTILES LEFT: {0}", rem), _hudSmallFont, white, GameEngine.LogicalWidth * 0.5f, barY + barH * 0.5f, _centerFormat);
                }

                // Lives icons on right
                g.DrawString("SHIPS", _hudLabelFont, cyan, GameEngine.LogicalWidth - 18f, 13f, _rightFormat);
                for (int i = 0; i < engine.Lives; i++)
                {
                    float lx = GameEngine.LogicalWidth - 28f - i * 24f;
                    float ly = 38f;
                    PointF[] miniJet = new PointF[]
                    {
                        new PointF(lx, ly - 8f),
                        new PointF(lx + 7f, ly + 6f),
                        new PointF(lx, ly + 3f),
                        new PointF(lx - 7f, ly + 6f)
                    };
                    g.FillPolygon(white, miniJet);
                }
            }

            // Bottom subtle bar
            float botY = GameEngine.LogicalHeight - GameEngine.HudBottomHeight;
            using (SolidBrush botBg = new SolidBrush(Color.FromArgb(216, 10, 14, 28)))
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(195, 210, 224)))
            using (SolidBrush gold = new SolidBrush(Color.Gold))
            {
                g.FillRectangle(botBg, 0f, botY, GameEngine.LogicalWidth, GameEngine.HudBottomHeight);
                string rescueTxt = engine.ParachuteCombo > 0
                    ? string.Format("PARACHUTE CHAIN: x{0} (NEXT +{1})", engine.ParachuteCombo, Math.Min(5, engine.ParachuteCombo + 1) * 1000)
                    : "PARACHUTE RESCUE: +1000..+5000";
                g.DrawString(rescueTxt, _hudSmallFont, engine.ParachuteCombo > 0 ? gold : dim, 16f, botY + 9f);

                string rightHint = string.Format("MOVE: WASD/ARROWS  FIRE: SPACE/Z  PAUSE: P  SFX: M ({0})  CRT: C", muted ? "OFF" : "ON");
                g.DrawString(rightHint, _hudSmallFont, dim, GameEngine.LogicalWidth - 14f, botY + 16f, _rightFormat);
            }
        }

        private void DrawTitleOverlay(Graphics g, GameEngine engine)
        {
            using (SolidBrush veil = new SolidBrush(Color.FromArgb(115, 6, 12, 32)))
            {
                g.FillRectangle(veil, 0f, 0f, GameEngine.LogicalWidth, GameEngine.LogicalHeight);
            }

            // Main Arcade Logo
            float cx = GameEngine.LogicalWidth * 0.5f;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(200, 12, 16, 38)))
            using (LinearGradientBrush logoGrad = new LinearGradientBrush(
                new RectangleF(cx - 260f, 95f, 520f, 110f),
                Color.FromArgb(255, 240, 88),
                Color.FromArgb(255, 92, 54),
                LinearGradientMode.Vertical))
            {
                g.DrawString("TIME PILOT", _titleFont, shadow, cx + 5f, 155f, _centerFormat);
                g.DrawString("TIME PILOT", _titleFont, logoGrad, cx, 150f, _centerFormat);
            }

            using (SolidBrush cyan = new SolidBrush(Color.Cyan))
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush gold = new SolidBrush(Color.Gold))
            {
                g.DrawString("360° OMNIDIRECTIONAL ARCADE SHOOTER  (C# EDITION)", _subtitleFont, cyan, cx, 222f, _centerFormat);

                // Era timeline badges
                float startX = cx - 280f;
                for (int i = 0; i < EraConfig.AllEras.Length; i++)
                {
                    EraConfig era = EraConfig.AllEras[i];
                    float bx = startX + i * 140f;
                    RectangleF badge = new RectangleF(bx - 56f, 262f, 112f, 52f);
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(185, era.SkyTop)))
                    using (Pen pen = new Pen(era.AccentColor, 2f))
                    {
                        g.FillRectangle(bg, badge);
                        g.DrawRectangle(pen, badge.X, badge.Y, badge.Width, badge.Height);
                    }
                    g.DrawString(era.Year.ToString(), _hudValueFont, gold, bx, 279f, _centerFormat);
                    string shortName = era.Title.Replace("AGE OF ", "");
                    g.DrawString(shortName, _hudSmallFont, white, bx, 300f, _centerFormat);
                }

                // Controls panel
                RectangleF panel = new RectangleF(cx - 310f, 355f, 620f, 185f);
                using (SolidBrush pbg = new SolidBrush(Color.FromArgb(190, 10, 16, 36)))
                using (Pen pborder = new Pen(Color.FromArgb(180, 90, 210, 255), 2f))
                {
                    g.FillRectangle(pbg, panel);
                    g.DrawRectangle(pborder, panel.X, panel.Y, panel.Width, panel.Height);
                }

                g.DrawString("CONTROLS & RULES", _subtitleFont, gold, cx, 382f, _centerFormat);
                g.DrawString("STEER 360° : Arrow Keys  or  W A S D", _hudLabelFont, white, cx, 416f, _centerFormat);
                g.DrawString("RAPID FIRE : Space  or  Z  or  J", _hudLabelFont, white, cx, 442f, _centerFormat);
                g.DrawString("PAUSE: P / ESC   |   MUTE: M   |   CRT: C   |   FULLSCREEN: F11", _hudSmallFont, cyan, cx, 470f, _centerFormat);
                g.DrawString("Shoot down era hostiles, rescue parachuting pilots, destroy the Mothership!", _hudSmallFont, gold, cx, 504f, _centerFormat);

                g.DrawString(string.Format("HIGH SCORE: {0:D7}", engine.HighScore), _hudValueFont, gold, cx, 578f, _centerFormat);

                if (((int)(engine.GameTime * 2.4f) % 2) == 0)
                {
                    g.DrawString("PRESS ENTER OR SPACE TO LAUNCH", _subtitleFont, white, cx, 632f, _centerFormat);
                }
            }
        }

        private void DrawStageIntroOverlay(Graphics g, GameEngine engine)
        {
            float cx = GameEngine.LogicalWidth * 0.5f;
            float cy = GameEngine.PlayCenterY;

            using (SolidBrush box = new SolidBrush(Color.FromArgb(185, 8, 12, 26)))
            using (Pen border = new Pen(engine.CurrentEra.AccentColor, 2.5f))
            using (SolidBrush gold = new SolidBrush(Color.Gold))
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                g.FillRectangle(box, cx - 230f, cy - 80f, 460f, 150f);
                g.DrawRectangle(border, cx - 230f, cy - 80f, 460f, 150f);
                g.DrawString(string.Format("A.D. {0}", engine.CurrentEra.Year), _bannerFont, gold, cx, cy - 34f, _centerFormat);
                g.DrawString(engine.CurrentEra.Title, _subtitleFont, white, cx, cy + 16f, _centerFormat);
                g.DrawString(string.Format("DESTROY {0} HOSTILES TO SUMMON {1}", engine.EraQuota, engine.CurrentEra.BossName), _hudSmallFont, gold, cx, cy + 46f, _centerFormat);
            }
        }

        private void DrawBossWarningBanner(Graphics g, GameEngine engine)
        {
            if (((int)(engine.GameTime * 8f) % 2) == 0) return;

            float cx = GameEngine.LogicalWidth * 0.5f;
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(195, 130, 12, 18)))
            using (Pen border = new Pen(Color.Yellow, 2f))
            using (SolidBrush txt = new SolidBrush(Color.Yellow))
            {
                g.FillRectangle(bg, cx - 250f, 82f, 500f, 46f);
                g.DrawRectangle(border, cx - 250f, 82f, 500f, 46f);
                g.DrawString(string.Format("WARNING! {0} APPROACHING!", engine.CurrentEra.BossName), _subtitleFont, txt, cx, 105f, _centerFormat);
            }
        }

        private void DrawWarpBanner(Graphics g, GameEngine engine)
        {
            float cx = GameEngine.LogicalWidth * 0.5f;
            using (SolidBrush shadow = new SolidBrush(Color.Black))
            using (SolidBrush cyan = new SolidBrush(Color.Cyan))
            using (SolidBrush gold = new SolidBrush(Color.Gold))
            {
                string title = "TIME WARP!";
                string sub = string.Format("ENTERING A.D. {0}...", engine.NextEraYear);
                g.DrawString(title, _bannerFont, shadow, cx + 3f, 153f, _centerFormat);
                g.DrawString(title, _bannerFont, cyan, cx, 150f, _centerFormat);
                g.DrawString(sub, _subtitleFont, gold, cx, 198f, _centerFormat);
            }
        }

        private void DrawPauseOverlay(Graphics g)
        {
            using (SolidBrush veil = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush cyan = new SolidBrush(Color.Cyan))
            {
                g.FillRectangle(veil, 0f, 0f, GameEngine.LogicalWidth, GameEngine.LogicalHeight);
                g.DrawString("PAUSED", _bannerFont, white, GameEngine.LogicalWidth * 0.5f, GameEngine.PlayCenterY - 18f, _centerFormat);
                g.DrawString("PRESS P OR ESC TO RESUME  |  R TO TITLE", _hudLabelFont, cyan, GameEngine.LogicalWidth * 0.5f, GameEngine.PlayCenterY + 30f, _centerFormat);
            }
        }

        private void DrawGameOverOverlay(Graphics g, GameEngine engine)
        {
            float cx = GameEngine.LogicalWidth * 0.5f;
            float cy = GameEngine.PlayCenterY;

            using (SolidBrush veil = new SolidBrush(Color.FromArgb(165, 8, 8, 20)))
            using (SolidBrush red = new SolidBrush(Color.FromArgb(255, 82, 82)))
            using (SolidBrush gold = new SolidBrush(Color.Gold))
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                g.FillRectangle(veil, 0f, 0f, GameEngine.LogicalWidth, GameEngine.LogicalHeight);
                g.DrawString("GAME OVER", _titleFont, red, cx, cy - 75f, _centerFormat);
                g.DrawString(string.Format("FINAL SCORE: {0:D7}", engine.Score), _hudValueFont, white, cx, cy + 4f, _centerFormat);
                g.DrawString(string.Format("REACHED A.D. {0} (LOOP {1})", engine.CurrentEra.Year, engine.LoopCount), _subtitleFont, gold, cx, cy + 40f, _centerFormat);

                if (engine.NewHighScoreAchieved)
                {
                    using (SolidBrush lime = new SolidBrush(Color.LimeGreen))
                    {
                        g.DrawString("NEW HIGH SCORE RECORDED!", _subtitleFont, lime, cx, cy + 78f, _centerFormat);
                    }
                }

                if (((int)(engine.GameTime * 2.5f) % 2) == 0)
                {
                    g.DrawString("PRESS ENTER OR SPACE TO PLAY AGAIN  |  ESC FOR TITLE", _hudLabelFont, white, cx, cy + 128f, _centerFormat);
                }
            }
        }

        private void DrawScanlines(Graphics g)
        {
            using (Pen scan = new Pen(Color.FromArgb(34, 0, 0, 0), 1f))
            {
                for (float y = 0f; y < GameEngine.LogicalHeight; y += 3f)
                {
                    g.DrawLine(scan, 0f, y, GameEngine.LogicalWidth, y);
                }
            }
        }

        public void Dispose()
        {
            _hudLabelFont.Dispose();
            _hudValueFont.Dispose();
            _hudSmallFont.Dispose();
            _titleFont.Dispose();
            _subtitleFont.Dispose();
            _bannerFont.Dispose();
            _popupFont.Dispose();
            _centerFormat.Dispose();
            _rightFormat.Dispose();
        }
    }
}
