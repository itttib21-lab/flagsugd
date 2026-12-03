package com.flagsugd

/** Упрощённая палитра, которой описываются все флаги в базе. */
enum class Swatch(val ru: String, val r: Int, val g: Int, val b: Int) {
    W("белый", 245, 245, 245),
    S("серый", 150, 150, 150),
    K("чёрный", 25, 25, 25),
    R("красный", 200, 30, 40),
    M("тёмно-красный", 130, 20, 35),
    O("оранжевый", 235, 140, 30),
    Y("жёлтый", 245, 205, 50),
    G("зелёный", 30, 130, 70),
    C("голубой", 95, 160, 225),
    B("синий", 30, 70, 175),
    N("тёмно-синий", 10, 35, 120),
    P("фиолетовый", 130, 65, 160);

    companion object {
        /**
         * Переводит цвет пикселя в ближайший "флаговый" цвет.
         * Работает в HSV, поэтому устойчив к яркости освещения.
         */
        fun classify(r: Int, g: Int, b: Int): Swatch {
            val rf = r / 255f
            val gf = g / 255f
            val bf = b / 255f
            val max = maxOf(rf, gf, bf)
            val min = minOf(rf, gf, bf)
            val v = max
            val s = if (max <= 0.0001f) 0f else (max - min) / max
            val hue = hue(rf, gf, bf, max, min)

            if (v < 0.20f) return K
            if (s < 0.16f) return if (v > 0.70f) W else S

            return when {
                hue < 16f || hue >= 345f -> if (v < 0.55f) M else R
                hue < 42f -> if (v < 0.42f) M else O
                hue < 70f -> Y
                hue < 165f -> G
                hue < 200f -> C
                hue < 250f -> if (v < 0.52f) N else B
                hue < 320f -> if (v < 0.45f) N else P
                else -> P
            }
        }

        private fun hue(r: Float, g: Float, b: Float, max: Float, min: Float): Float {
            val d = max - min
            if (d < 0.0001f) return 0f
            val h = when (max) {
                r -> ((g - b) / d) % 6f
                g -> (b - r) / d + 2f
                else -> (r - g) / d + 4f
            }
            return ((h * 60f) + 360f) % 360f
        }
    }
}
