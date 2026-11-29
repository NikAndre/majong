using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Арт-заглушки прототипа, нарисованные кодом один раз при старте: лицо плитки, тень, 15 иконок видов
    /// (разные силуэты — различимы и в ч/б, плюс разные цвета), рубашка «?», лёд, замок, место лотка.
    /// Тестовая фикстура вместо пака: когда появится загрузка паков, иконки придут из pack.json.
    /// </summary>
    public sealed class StubSprites
    {
        public const int KindCount = 15;
        private const int Size = 128;

        public Sprite Face { get; private set; }
        public Sprite Slot { get; private set; }
        public Sprite Back { get; private set; }
        public Sprite Ice { get; private set; }
        public Sprite Lock { get; private set; }
        public Sprite White { get; private set; }
        /// <summary>Круг — подложка счётчика бустера.</summary>
        public Sprite Circle { get; private set; }
        public Sprite UndoIcon { get; private set; }
        public Sprite ShuffleIcon { get; private set; }
        public Sprite HintIcon { get; private set; }
        public Sprite ExtraSlotIcon { get; private set; }
        public Sprite SecondChanceIcon { get; private set; }

        private readonly Sprite[] _icons = new Sprite[KindCount];

        /// <summary>Цвета видов: насыщенные и разной яркости, но главное отличие — силуэт.</summary>
        private static readonly Color[] KindColors =
        {
            new Color(0.85f, 0.16f, 0.16f), // 0 круг — красный
            new Color(0.13f, 0.38f, 0.85f), // 1 квадрат — синий
            new Color(0.13f, 0.62f, 0.25f), // 2 треугольник — зелёный
            new Color(0.95f, 0.55f, 0.05f), // 3 ромб — оранжевый
            new Color(0.95f, 0.75f, 0.05f), // 4 звезда — золотой
            new Color(0.55f, 0.20f, 0.75f), // 5 плюс — фиолетовый
            new Color(0.05f, 0.60f, 0.62f), // 6 кольцо — бирюзовый
            new Color(0.90f, 0.30f, 0.60f), // 7 шестиугольник — розовый
            new Color(0.15f, 0.15f, 0.20f), // 8 крест — почти чёрный
            new Color(0.50f, 0.30f, 0.12f), // 9 треугольник вниз — коричневый
            new Color(0.40f, 0.55f, 0.10f), // 10 полукруг — оливковый
            new Color(0.10f, 0.20f, 0.50f), // 11 рамка — тёмно-синий
            new Color(0.70f, 0.10f, 0.30f), // 12 две полосы — малиновый
            new Color(0.30f, 0.70f, 0.95f), // 13 полумесяц — голубой
            new Color(0.45f, 0.45f, 0.50f), // 14 шеврон — серый
        };

        public Sprite GetIcon(int kind) => _icons[kind % KindCount];
        public Color GetIconColor(int kind) => KindColors[kind % KindCount];

        public static StubSprites Create()
        {
            var s = new StubSprites();
            s.Face = Make(FaceAlpha);
            s.Slot = Make(SlotAlpha);
            s.Back = Make(p => Fill(BackDots(p)));
            s.Ice = Make(IceAlpha);
            s.Lock = Make(p => Fill(LockShape(p)));
            s.White = Make(p => 1f);
            s.Circle = Make(p => Fill(p.magnitude - 0.9f));
            s.UndoIcon = Make(p => Fill(UndoShape(p)));
            s.ShuffleIcon = Make(p => Fill(ShuffleShape(p)));
            s.HintIcon = Make(p => Fill(HintShape(p)));
            s.ExtraSlotIcon = Make(p => Fill(ExtraSlotShape(p)));
            s.SecondChanceIcon = Make(p => Fill(SecondChanceShape(p)));
            for (int k = 0; k < KindCount; k++)
            {
                int kind = k;
                s._icons[k] = Make(p => Fill(Icon(kind, p)));
            }
            return s;
        }

        private delegate float AlphaFunc(Vector2 p);

        /// <summary>Белая текстура с альфой из функции; p — координаты в [-1, 1], y вверх.</summary>
        private static Sprite Make(AlphaFunc alpha)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
                    float a = Mathf.Clamp01(alpha(p));
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        // ------------------------------------------------------------ SDF-примитивы (отрицательно внутри)

        private const float Px = 2f / Size;

        /// <summary>Сглаженная заливка по расстоянию со знаком.</summary>
        private static float Fill(float d) => Mathf.Clamp01(0.5f - d / (1.5f * Px));

        private static float Box(Vector2 p, Vector2 b)
        {
            float dx = Mathf.Abs(p.x) - b.x, dy = Mathf.Abs(p.y) - b.y;
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        private static float RoundBox(Vector2 p, float half, float r) => Box(p, new Vector2(half - r, half - r)) - r;

        private static float Triangle(Vector2 p, float r)
        {
            const float k = 1.7320508f;
            p.x = Mathf.Abs(p.x) - r;
            p.y = p.y + r / k;
            if (p.x + k * p.y > 0f) p = new Vector2(p.x - k * p.y, -k * p.x - p.y) / 2f;
            p.x -= Mathf.Clamp(p.x, -2f * r, 0f);
            return -p.magnitude * Mathf.Sign(p.y);
        }

        private static float Star5(Vector2 p, float r, float rf)
        {
            var k1 = new Vector2(0.809016994f, -0.587785252f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        private static float Hexagon(Vector2 p, float r)
        {
            var k = new Vector3(-0.866025404f, 0.5f, 0.577350269f);
            p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            var kxy = new Vector2(k.x, k.y);
            p -= 2f * Mathf.Min(Vector2.Dot(kxy, p), 0f) * kxy;
            p -= new Vector2(Mathf.Clamp(p.x, -k.z * r, k.z * r), r);
            return p.magnitude * Mathf.Sign(p.y);
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        private static Vector2 Rotate45(Vector2 p)
        {
            const float c = 0.70710678f;
            return new Vector2(c * (p.x - p.y), c * (p.x + p.y));
        }

        private static float Plus(Vector2 p) =>
            Mathf.Min(Box(p, new Vector2(0.78f, 0.24f)), Box(p, new Vector2(0.24f, 0.78f)));

        private static float Icon(int kind, Vector2 p)
        {
            switch (kind)
            {
                case 0: return p.magnitude - 0.78f;                                             // круг
                case 1: return Box(p, new Vector2(0.66f, 0.66f));                               // квадрат
                case 2: return Triangle(p + new Vector2(0f, 0.12f), 0.88f);                     // треугольник
                case 3: return (Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.88f) * 0.7071f;             // ромб
                case 4: return Star5(p + new Vector2(0f, 0.05f), 0.9f, 0.45f);                  // звезда
                case 5: return Plus(p);                                                         // плюс
                case 6: return Mathf.Abs(p.magnitude - 0.58f) - 0.2f;                           // кольцо
                case 7: return Hexagon(p, 0.72f);                                               // шестиугольник
                case 8: return Plus(Rotate45(p));                                               // крест
                case 9: return Triangle(new Vector2(p.x, -p.y) + new Vector2(0f, 0.12f), 0.88f); // треугольник вниз
                case 10:                                                                        // полукруг
                {
                    Vector2 q = p + new Vector2(0f, 0.3f);
                    return Mathf.Max(q.magnitude - 0.85f, -q.y);
                }
                case 11: return Mathf.Abs(Box(p, new Vector2(0.56f, 0.56f))) - 0.16f;           // рамка
                case 12:                                                                        // две полосы
                    return Mathf.Min(Box(p - new Vector2(0f, 0.36f), new Vector2(0.78f, 0.2f)),
                                     Box(p + new Vector2(0f, 0.36f), new Vector2(0.78f, 0.2f)));
                case 13:                                                                        // полумесяц
                    return Mathf.Max(p.magnitude - 0.8f, -((p - new Vector2(0.38f, 0.22f)).magnitude - 0.62f));
                default:                                                                        // шеврон
                    return Mathf.Min(Segment(p, new Vector2(-0.68f, -0.3f), new Vector2(0f, 0.4f)),
                                     Segment(p, new Vector2(0f, 0.4f), new Vector2(0.68f, -0.3f))) - 0.2f;
            }
        }

        // ------------------------------------------------------------ иконки бустеров (заглушки)

        /// <summary>Треугольник с вершиной в сторону dir (единичный вектор), центр c.</summary>
        private static float Arrowhead(Vector2 p, Vector2 c, Vector2 dir, float r)
        {
            Vector2 q = p - c;
            // Повернуть так, чтобы dir смотрел вверх (+y): Triangle смотрит вершиной вверх.
            var local = new Vector2(q.x * dir.y - q.y * dir.x, q.x * dir.x + q.y * dir.y);
            return Triangle(local, r);
        }

        /// <summary>«Отмена»: дуга против часовой стрелки со стрелкой.</summary>
        private static float UndoShape(Vector2 p)
        {
            float ring = Mathf.Abs(p.magnitude - 0.52f) - 0.12f;
            // Вырез в левой верхней четверти: дуга на три четверти круга.
            float arc = (p.x < -0.02f && p.y > 0.02f) ? 1f : ring;
            float head = Arrowhead(p, new Vector2(-0.52f, 0.2f), new Vector2(0f, 1f), 0.26f);
            return Mathf.Min(arc, head);
        }

        /// <summary>«Перемешать»: две перекрещённые стрелки вправо.</summary>
        private static float ShuffleShape(Vector2 p)
        {
            float a = Segment(p, new Vector2(-0.75f, -0.45f), new Vector2(0.35f, 0.45f)) - 0.11f;
            float b = Segment(p, new Vector2(-0.75f, 0.45f), new Vector2(0.35f, -0.45f)) - 0.11f;
            float ha = Arrowhead(p, new Vector2(0.52f, 0.45f), new Vector2(1f, 0f), 0.22f);
            float hb = Arrowhead(p, new Vector2(0.52f, -0.45f), new Vector2(1f, 0f), 0.22f);
            return Mathf.Min(Mathf.Min(a, b), Mathf.Min(ha, hb));
        }

        /// <summary>«Подсказка»: лампочка.</summary>
        private static float HintShape(Vector2 p)
        {
            float bulb = (p - new Vector2(0f, 0.2f)).magnitude - 0.52f;
            float neck = Box(p - new Vector2(0f, -0.38f), new Vector2(0.22f, 0.12f));
            float baseBox = Box(p - new Vector2(0f, -0.62f), new Vector2(0.16f, 0.08f));
            return Mathf.Min(bulb, Mathf.Min(neck, baseBox));
        }

        /// <summary>«+1 слот»: плюс и пустое место лотка.</summary>
        private static float ExtraSlotShape(Vector2 p)
        {
            float plus = Plus((p - new Vector2(-0.42f, 0f)) * 2.2f) / 2.2f;
            float frame = Mathf.Abs(Box(p - new Vector2(0.38f, 0f), new Vector2(0.36f, 0.36f))) - 0.08f;
            return Mathf.Min(plus, frame);
        }

        /// <summary>Второй шанс: сердце.</summary>
        private static float SecondChanceShape(Vector2 p)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), p.y + 0.1f);
            float lobe = (q - new Vector2(0.3f, 0.25f)).magnitude - 0.38f;
            float tip = Mathf.Max(Box(Rotate45(q), new Vector2(0.48f, 0.48f)), q.y - 0.35f);
            return Mathf.Min(lobe, tip);
        }

        private static float FaceAlpha(Vector2 p)
        {
            float d = RoundBox(p, 0.98f, 0.22f);
            float a = Fill(d);
            // Тонкая кромка: темнее у края, чтобы плитки читались на светлом и друг на друге.
            float edge = Mathf.Clamp01((d + 0.07f) / 0.05f);
            return a * (1f - 0.18f * edge);
        }

        private static float SlotAlpha(Vector2 p) => Fill(RoundBox(p, 0.96f, 0.2f));

        private static float IceAlpha(Vector2 p)
        {
            float body = Fill(RoundBox(p, 0.98f, 0.22f));
            // Диагональные блики.
            float streak = Mathf.Repeat((p.x + p.y) * 2.2f, 1f) < 0.12f ? 1f : 0.55f;
            return body * streak;
        }

        private static float BackDots(Vector2 p)
        {
            // Сетка 3×3 точек — рубашка «?».
            float gx = Mathf.Round(p.x / 0.5f) * 0.5f, gy = Mathf.Round(p.y / 0.5f) * 0.5f;
            gx = Mathf.Clamp(gx, -0.5f, 0.5f);
            gy = Mathf.Clamp(gy, -0.5f, 0.5f);
            return (p - new Vector2(gx, gy)).magnitude - 0.13f;
        }

        private static float LockShape(Vector2 p)
        {
            float body = Box(p + new Vector2(0f, 0.25f), new Vector2(0.62f, 0.45f));
            Vector2 q = p - new Vector2(0f, 0.25f);
            float shackle = Mathf.Abs(q.magnitude - 0.38f) - 0.12f;
            shackle = Mathf.Max(shackle, -q.y);
            float hole = (p + new Vector2(0f, 0.25f)).magnitude - 0.12f;
            return Mathf.Max(Mathf.Min(body, shackle), -hole);
        }
    }
}
