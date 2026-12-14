[MDHEADER]
{FILENAME("meas_", {FIELD("AuxIdentifier")}, "_", {GROUPVALUE("BEAM")}, ".xlsx")}
{GROUPBY(BEAM)}
{GROUPSHEET(FREQ)}
[/MDHEADER]
Вид измерения: {FIELD("MeasurementType", 4)}
Система координат: {FIELD("CoordinateSystem", 4)}
Тип камеры: {FIELD("ChamberType", 4)}
Антенна: {FIELD("AuxType", 4)};{FIELD("AuxIdentifier")}
Начало измерения: {FIELD("DateStart", 4)}
Ось сбора данных: {FIELD("DataAxis", 4)}
Частота: {GROUPVALUE("FREQ", 4)}
Дистанция в точке: {FIELD("MeasurementDistance", 4)}
Ширина полосы ПЧ: {FORMAT("0.0 Гц", {FIELD("IFBW")}, 4)}
Мощность: {FORMAT("0.00 дБм", {FIELD("P")}, 4)}
Режим синхронизации: {FIELD("SyncModeType", 4)}

{TABLE("POL1", "DATA", "AMP", "0.000", ";")}
