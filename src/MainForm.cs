using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TimePilot
{
    public sealed class MainForm : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeMessage
        {
            public IntPtr hWnd;
            public uint msg;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public Point p;
        }

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out NativeMessage lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        private readonly SoundEngine _sound;
        private readonly GameEngine _engine;
        private readonly GameRenderer _renderer;
        private readonly HashSet<Keys> _pressedKeys = new HashSet<Keys>();
        private readonly Stopwatch _clock = new Stopwatch();

        private long _lastTicks;
        private bool _isFullscreen;
        private FormBorderStyle _prevBorder;
        private FormWindowState _prevState;
        private Rectangle _prevBounds;

        public MainForm()
        {
            Text = "TIME PILOT (C# Arcade Edition)";
            ClientSize = new Size((int)GameEngine.LogicalWidth, (int)GameEngine.LogicalHeight);
            MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black;
            KeyPreview = true;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();

            _sound = new SoundEngine();
            _engine = new GameEngine(_sound);
            _renderer = new GameRenderer();

            _clock.Start();
            _lastTicks = _clock.ElapsedTicks;

            Application.Idle += OnApplicationIdle;
        }

        private bool IsApplicationIdle()
        {
            NativeMessage msg;
            return !PeekMessage(out msg, IntPtr.Zero, 0, 0, 0);
        }

        private void OnApplicationIdle(object sender, EventArgs e)
        {
            while (IsApplicationIdle() && !IsDisposed)
            {
                long now = _clock.ElapsedTicks;
                double elapsedSec = (double)(now - _lastTicks) / Stopwatch.Frequency;

                // Target ~60 FPS (16.67ms per frame)
                if (elapsedSec < 0.0155)
                {
                    Thread.Sleep(1);
                    continue;
                }

                _lastTicks = now;
                float dt = (float)elapsedSec;
                if (dt > 0.05f) dt = 0.05f;

                InputState input = ReadInput();
                _engine.Update(dt, input);
                Invalidate();
            }
        }

        private InputState ReadInput()
        {
            InputState s = new InputState();
            s.Up = _pressedKeys.Contains(Keys.Up) || _pressedKeys.Contains(Keys.W);
            s.Down = _pressedKeys.Contains(Keys.Down) || _pressedKeys.Contains(Keys.S);
            s.Left = _pressedKeys.Contains(Keys.Left) || _pressedKeys.Contains(Keys.A);
            s.Right = _pressedKeys.Contains(Keys.Right) || _pressedKeys.Contains(Keys.D);
            s.Fire = _pressedKeys.Contains(Keys.Space) || _pressedKeys.Contains(Keys.Z) || _pressedKeys.Contains(Keys.J);
            return s;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            bool newlyPressed = _pressedKeys.Add(e.KeyCode);

            if (newlyPressed)
            {
                if (e.KeyCode == Keys.F11 || (e.Alt && e.KeyCode == Keys.Enter))
                {
                    ToggleFullscreen();
                    e.Handled = true;
                    return;
                }

                if (e.KeyCode == Keys.M)
                {
                    _sound.Muted = !_sound.Muted;
                    return;
                }

                if (e.KeyCode == Keys.C)
                {
                    _renderer.ShowScanlines = !_renderer.ShowScanlines;
                    return;
                }

                if (_engine.Phase == GamePhase.Title)
                {
                    if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        _engine.StartNewGame();
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        Close();
                    }
                }
                else if (_engine.Phase == GamePhase.GameOver)
                {
                    if (_engine.PhaseTimer > 0.4f && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
                    {
                        _engine.StartNewGame();
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        _engine.EnterTitle();
                    }
                }
                else if (_engine.Phase == GamePhase.Playing)
                {
                    if (e.KeyCode == Keys.P || e.KeyCode == Keys.Escape)
                    {
                        _engine.Paused = !_engine.Paused;
                    }
                    else if (_engine.Paused && e.KeyCode == Keys.R)
                    {
                        _engine.EnterTitle();
                    }
                }
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            _pressedKeys.Remove(e.KeyCode);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _pressedKeys.Clear();
            if (_engine.Phase == GamePhase.Playing)
            {
                _engine.Paused = true;
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Left || keyData == Keys.Right)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        private void ToggleFullscreen()
        {
            if (!_isFullscreen)
            {
                _prevBorder = FormBorderStyle;
                _prevState = WindowState;
                _prevBounds = Bounds;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
                _isFullscreen = true;
            }
            else
            {
                FormBorderStyle = _prevBorder;
                WindowState = _prevState;
                Bounds = _prevBounds;
                _isFullscreen = false;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.Black);

            float scaleX = ClientSize.Width / GameEngine.LogicalWidth;
            float scaleY = ClientSize.Height / GameEngine.LogicalHeight;
            float scale = Math.Min(scaleX, scaleY);
            if (scale <= 0.01f) return;

            float offsetX = (ClientSize.Width - GameEngine.LogicalWidth * scale) * 0.5f;
            float offsetY = (ClientSize.Height - GameEngine.LogicalHeight * scale) * 0.5f;

            g.TranslateTransform(offsetX, offsetY);
            g.ScaleTransform(scale, scale);
            g.SetClip(new RectangleF(0f, 0f, GameEngine.LogicalWidth, GameEngine.LogicalHeight));

            _renderer.Render(g, _engine, _sound.Muted);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Application.Idle -= OnApplicationIdle;
            _renderer.Dispose();
            _sound.Dispose();
            base.OnFormClosed(e);
        }
    }
}
