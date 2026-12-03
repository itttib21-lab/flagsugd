package com.flagsugd

/**
 * База флагов. Каждый флаг описан сеткой 3x3 "флаговых" цветов
 * (строки сверху вниз, столбцы слева направо) — этого достаточно,
 * чтобы отличить большинство простых флагов друг от друга.
 */
object Flags {

    data class Flag(
        val code: String,          // ISO-3166 alpha-2
        val name: String,          // название по-русски
        val grid: Array<Array<Swatch>>
    ) {
        /** Эмодзи флага из кода страны. */
        fun emoji(): String {
            val base = 0x1F1E6
            val sb = StringBuilder()
            code.uppercase().forEach { ch ->
                val idx = ch - 'A'
                if (idx in 0..25) sb.appendCodePoint(base + idx)
            }
            return sb.toString()
        }
    }

    private fun flag(code: String, name: String, pattern: String): Flag {
        val rows = pattern.split("/")
        require(rows.size == 3) { "bad pattern $pattern" }
        val grid = rows.map { row ->
            require(row.length == 3) { "bad pattern $pattern" }
            row.map { ch -> Swatch.valueOf(ch.uppercaseChar().toString()) }.toTypedArray()
        }.toTypedArray()
        return Flag(code, name, grid)
    }

    val ALL: List<Flag> = listOf(
        flag("RU", "Россия", "WWW/BBB/RRR"),
        flag("UA", "Украина", "NNN/NNN/YYY"),
        flag("KZ", "Казахстан", "CCC/CYC/CCC"),
        flag("BY", "Беларусь", "RRR/RRR/GGG"),
        flag("UZ", "Узбекистан", "CCC/WWW/GGG"),
        flag("DE", "Германия", "KKK/RRR/YYY"),
        flag("FR", "Франция", "BWR/BWR/BWR"),
        flag("IT", "Италия", "GWR/GWR/GWR"),
        flag("NL", "Нидерланды", "RRR/WWW/BBB"),
        flag("BE", "Бельгия", "KYR/KYR/KYR"),
        flag("PL", "Польша", "WWW/WWW/RRR"),
        flag("AT", "Австрия", "RRR/WWW/RRR"),
        flag("LV", "Латвия", "MMM/WWW/MMM"),
        flag("HU", "Венгрия", "RRR/WWW/GGG"),
        flag("BG", "Болгария", "WWW/GGG/RRR"),
        flag("LT", "Литва", "YYY/GGG/RRR"),
        flag("EE", "Эстония", "BBB/KKK/WWW"),
        flag("FI", "Финляндия", "WBW/BBB/WBW"),
        flag("SE", "Швеция", "BYB/YYY/BYB"),
        flag("NO", "Норвегия", "RWR/WBW/RWR"),
        flag("DK", "Дания", "RWR/WWW/RWR"),
        flag("IS", "Исландия", "BWB/WRW/BWB"),
        flag("CH", "Швейцария", "RRR/RWR/RRR"),
        flag("JP", "Япония", "WWW/WRW/WWW"),
        flag("CN", "Китай", "RYR/RRR/RRR"),
        flag("VN", "Вьетнам", "RRR/RYR/RRR"),
        flag("TR", "Турция", "RRR/RWR/RRR"),
        flag("US", "США", "BRW/RWR/WRW"),
        flag("GB", "Великобритания", "BWB/WRW/BWB"),
        flag("CA", "Канада", "RWR/RWR/RWR"),
        flag("BR", "Бразилия", "GGG/GYG/GGG"),
        flag("AR", "Аргентина", "CCC/WWW/CCC"),
        flag("IN", "Индия", "OOO/WWW/GGG"),
        flag("IE", "Ирландия", "GWO/GWO/GWO"),
        flag("MX", "Мексика", "GWR/GWR/GWR"),
        flag("ES", "Испания", "RRR/YYY/RRR"),
        flag("PT", "Португалия", "GRR/GRR/GRR"),
        flag("GR", "Греция", "BWB/WBW/BWB"),
        flag("IL", "Израиль", "BBB/WWW/BBB"),
        flag("KR", "Южная Корея", "WWW/WRW/WBW"),
        flag("SA", "Саудовская Аравия", "GGG/GWG/GGG"),
        flag("PK", "Пакистан", "GGG/GWG/GGG"),
        flag("IR", "Иран", "GGG/WWW/RRR"),
        flag("EG", "Египет", "RRR/WWW/KKK"),
        flag("NG", "Нигерия", "GWG/GWG/GWG"),
        flag("KE", "Кения", "KKK/RRR/GGG"),
        flag("CU", "Куба", "RBB/RBB/RBB"),
        flag("CZ", "Чехия", "WWB/WWB/RRR"),
        flag("SK", "Словакия", "WWW/BBB/RRR"),
        flag("SI", "Словения", "WWW/BBB/RRR"),
        flag("RS", "Сербия", "RRR/BBB/WWW"),
        flag("HR", "Хорватия", "RRR/WWW/BBB"),
        flag("RO", "Румыния", "BYR/BYR/BYR"),
        flag("ID", "Индонезия", "RRR/WWW/WWW"),
        flag("TH", "Таиланд", "RWR/WBW/RWR"),
        flag("AE", "ОАЭ", "RGG/RWW/RKK")
    )
}
