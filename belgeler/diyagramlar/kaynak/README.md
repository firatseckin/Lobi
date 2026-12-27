# Diyagram kaynakları

- `*.puml`: PlantUML kaynakları (sınıf, use-case, aktivite, sequence, etkileşim, ER). Ortak görünüm `ortak.iuml` dosyasında.
- `gant.py`: GANT iş akış diyagramı (matplotlib). Tarihler projenin commit geçmişinden ve kalan plandan alınmıştır.

Yeniden üretmek için (Java ve Graphviz kurulu olmalı):

```
java -jar plantuml.jar -charset UTF-8 -tpng -o .. *.puml
python gant.py
```
