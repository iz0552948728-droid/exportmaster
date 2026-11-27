[MDHEADER]
{FILENAME("meas_", {FIELD("AuxIdentifier")}, "_", {GROUPVALUE("POL1")}, ".xlsx")}
{GROUPBY(POL1)}
{GROUPSHEET(FREQ)}
[/MDHEADER]
Вид измерения: {FIELD("MeasurementType", 4)}
Система координат: {FIELD("CoordinateSystem", 6)}
Тип камеры: {FIELD("ChamberType")}
Антенна: {FIELD("AuxType")};{FIELD("AuxIdentifier")}
Начало измерения: {FIELD("DateStart")}
Ось сбора данных: {FIELD("DataAxis")}
Частота: {GROUPVALUE("FREQ")}
Дистанция в точке: {FIELD("MeasurementDistance")}
Ширина полосы ПЧ: {FORMAT("0.0 Гц", {FIELD("IFBW")})}
Мощность: {FORMAT("0.00 дБм", {FIELD("P")})}
Режим синхронизации: {FIELD("SyncModeType")}

{TABLE("POS", "DATA", "AMP", "0.000", ";")}
