package com.flagsugd

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Matrix
import android.media.ExifInterface
import android.net.Uri
import android.os.Bundle
import android.speech.tts.TextToSpeech
import android.widget.Button
import android.widget.ImageView
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.FileProvider
import java.io.File
import java.util.Locale

class MainActivity : AppCompatActivity() {

    private lateinit var preview: ImageView
    private lateinit var resultText: TextView
    private lateinit var copyButton: Button
    private lateinit var speakSwitch: Switch

    private var photoUri: Uri? = null
    private var bestName: String? = null
    private var tts: TextToSpeech? = null

    private val takePicture =
        registerForActivityResult(ActivityResultContracts.TakePicture()) { ok ->
            if (ok) photoUri?.let { analyzeUri(it) }
        }

    private val pickImage =
        registerForActivityResult(ActivityResultContracts.GetContent()) { uri ->
            uri?.let { analyzeUri(it) }
        }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)

        preview = findViewById(R.id.preview)
        resultText = findViewById(R.id.resultText)
        copyButton = findViewById(R.id.copyButton)
        speakSwitch = findViewById(R.id.speakSwitch)

        findViewById<Button>(R.id.shootButton).setOnClickListener { shoot() }
        findViewById<Button>(R.id.galleryButton).setOnClickListener { pickImage.launch("image/*") }
        findViewById<Button>(R.id.tiktokButton).setOnClickListener { openTikTok() }

        copyButton.setOnClickListener { copyResult() }
        copyButton.isEnabled = false

        tts = TextToSpeech(this) { status ->
            if (status == TextToSpeech.SUCCESS) {
                tts?.language = Locale("ru", "RU")
            }
        }
    }

    override fun onDestroy() {
        tts?.stop()
        tts?.shutdown()
        super.onDestroy()
    }

    private fun shoot() {
        val dir = File(cacheDir, "photos").apply { mkdirs() }
        val file = File(dir, "flag_${System.currentTimeMillis()}.jpg")
        val uri = FileProvider.getUriForFile(this, "$packageName.fileprovider", file)
        photoUri = uri
        runCatching { takePicture.launch(uri) }
            .onFailure { Toast.makeText(this, "Камера недоступна", Toast.LENGTH_SHORT).show() }
    }

    private fun analyzeUri(uri: Uri) {
        val bitmap = runCatching { loadBitmap(uri) }.getOrNull()
        if (bitmap == null) {
            Toast.makeText(this, "Не удалось открыть картинку", Toast.LENGTH_SHORT).show()
            return
        }
        preview.setImageBitmap(bitmap)
        render(FlagMatcher.recognize(bitmap, topN = 3))
    }

    private fun render(matches: List<FlagMatcher.Match>) {
        copyButton.isEnabled = matches.isNotEmpty()
        if (matches.isEmpty()) {
            resultText.text = getString(R.string.result_empty)
            bestName = null
            return
        }
        val best = matches.first()
        bestName = best.flag.name

        val sb = StringBuilder()
        if (best.score < 55f) {
            sb.append(getString(R.string.result_unsure)).append("\n\n")
        } else {
            sb.append(getString(R.string.result_best, best.flag.name, best.flag.emoji(), best.score.toInt()))
                .append("\n\n")
        }
        sb.append(getString(R.string.result_others)).append('\n')
        matches.forEach { m ->
            sb.append("• ${m.flag.name} ${m.flag.emoji()} — ${m.score.toInt()}%\n")
        }
        resultText.text = sb.toString()

        if (speakSwitch.isChecked && best.score >= 55f) {
            tts?.speak(best.flag.name, TextToSpeech.QUEUE_FLUSH, null, "flag")
        }
    }

    private fun copyResult() {
        val name = bestName ?: return
        val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
        cm.setPrimaryClip(ClipData.newPlainText("flag", name))
        Toast.makeText(this, getString(R.string.copied, name), Toast.LENGTH_SHORT).show()
    }

    private fun openTikTok() {
        val packages = listOf("com.zhiliaoapp.musically", "com.ss.android.ugc.trill")
        for (pkg in packages) {
            val intent = packageManager.getLaunchIntentForPackage(pkg)
            if (intent != null) {
                startActivity(intent)
                return
            }
        }
        runCatching { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://www.tiktok.com/live"))) }
            .onFailure { Toast.makeText(this, "TikTok не установлен", Toast.LENGTH_SHORT).show() }
    }

    private fun loadBitmap(uri: Uri): Bitmap? {
        val resolver = contentResolver
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        resolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, bounds) }

        val opts = BitmapFactory.Options().apply {
            inSampleSize = maxOf(1, minOf(bounds.outWidth, bounds.outHeight) / 900)
        }
        val raw = resolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, opts) }
            ?: return null

        val rotation = runCatching {
            resolver.openInputStream(uri)?.use { stream ->
                when (ExifInterface(stream).getAttributeInt(ExifInterface.TAG_ORIENTATION, 1)) {
                    ExifInterface.ORIENTATION_ROTATE_90 -> 90f
                    ExifInterface.ORIENTATION_ROTATE_180 -> 180f
                    ExifInterface.ORIENTATION_ROTATE_270 -> 270f
                    else -> 0f
                }
            } ?: 0f
        }.getOrDefault(0f)

        if (rotation == 0f) return raw
        val matrix = Matrix().apply { postRotate(rotation) }
        return Bitmap.createBitmap(raw, 0, 0, raw.width, raw.height, matrix, true)
    }
}
