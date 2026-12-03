package com.flagsugd

import android.graphics.Bitmap
import kotlin.math.max
import kotlin.math.roundToInt

/**
 * Распознавание флагов без интернета и без нейросетей:
 * берём центральную часть картинки, сжимаем её до сетки 3x3,
 * каждый сектор переводим в "флаговый" цвет и сравниваем с базой.
 */
object FlagMatcher {

    data class Match(val flag: Flags.Flag, val score: Float)

    private const val GRID = 3

    fun recognize(bitmap: Bitmap, cropFraction: Float = 0.72f, topN: Int = 3): List<Match> {
        val observed = sampleGrid(bitmap, cropFraction)
        return Flags.ALL
            .map { Match(it, similarity(observed, it.grid)) }
            .sortedByDescending { it.score }
            .take(topN)
    }

    /** Усредняет цвет каждого сектора центрального квадрата и переводит его в Swatch. */
    fun sampleGrid(bitmap: Bitmap, cropFraction: Float): Array<Array<Swatch>> {
        val side = minOf(bitmap.width, bitmap.height)
        val crop = (side * cropFraction.coerceIn(0.2f, 1f)).roundToInt().coerceAtLeast(GRID)
        val left = (bitmap.width - crop) / 2
        val top = (bitmap.height - crop) / 2
        val cell = crop / GRID
        val grid = Array(GRID) { Array(GRID) { Swatch.W } }

        for (row in 0 until GRID) {
            for (col in 0 until GRID) {
                var sumR = 0L
                var sumG = 0L
                var sumB = 0L
                var count = 0L
                val x0 = left + col * cell
                val y0 = top + row * cell
                val step = max(1, cell / 24)
                var y = y0
                while (y < minOf(y0 + cell, bitmap.height)) {
                    var x = x0
                    while (x < minOf(x0 + cell, bitmap.width)) {
                        val px = bitmap.getPixel(x, y)
                        val a = (px ushr 24) and 0xFF
                        if (a > 40) {
                            sumR += (px shr 16) and 0xFF
                            sumG += (px shr 8) and 0xFF
                            sumB += px and 0xFF
                            count++
                        }
                        x += step
                    }
                    y += step
                }
                grid[row][col] = if (count == 0L) Swatch.W else Swatch.classify(
                    (sumR / count).toInt(),
                    (sumG / count).toInt(),
                    (sumB / count).toInt()
                )
            }
        }
        return grid
    }

    /**
     * Похожесть 0..100. Полное совпадение цвета — 1.0, близкие оттенки — 0.75.
     * Дополнительно сравниваем цвет по RGB, чтобы развести похожие флаги.
     */
    fun similarity(observed: Array<Array<Swatch>>, template: Array<Array<Swatch>>): Float {
        var total = 0f
        var cells = 0
        for (row in 0 until GRID) {
            for (col in 0 until GRID) {
                val o = observed[row][col]
                val t = template[row][col]
                total += when {
                    o == t -> 1f
                    family(o) == family(t) -> 0.85f
                    else -> 0f
                }
                cells++
            }
        }
        val colourScore = total / cells
        // мягкий штраф за разницу яркости/насыщенности в тех же секторах
        val rgbPenalty = distance(observed, template) / 255f * 0.12f
        return ((colourScore - rgbPenalty).coerceIn(0f, 1f) * 100f)
    }

    private fun family(s: Swatch): Int = when (s) {
        Swatch.R, Swatch.M -> 0
        Swatch.B, Swatch.N -> 1
        Swatch.C, Swatch.B -> 1
        Swatch.W, Swatch.S -> 2
        Swatch.K -> 3
        else -> 100 + s.ordinal
    }

    private fun distance(a: Array<Array<Swatch>>, b: Array<Array<Swatch>>): Float {
        var sum = 0f
        for (row in 0 until GRID) {
            for (col in 0 until GRID) {
                val x = a[row][col]
                val y = b[row][col]
                val dr = (x.r - y.r).toFloat()
                val dg = (x.g - y.g).toFloat()
                val db = (x.b - y.b).toFloat()
                sum += kotlin.math.sqrt(dr * dr + dg * dg + db * db)
            }
        }
        return sum / (GRID * GRID)
    }
}
