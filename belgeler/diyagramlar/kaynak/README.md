# Diyagram kaynakları

- `*.puml`: PlantUML kaynakları (sınıf, use-case, aktivite, sequence, etkileşim, ER). Ortak görünüm `ortak.iuml` dosyasında.
- `gant.py`: GANT iş akış diyagramı (matplotlib). Biten işlerin tarihleri projenin commit geçmişinden, kalanlar plandan alınmıştır. Çıktısını bir üst klasöre yazar.

Yeniden üretmek için (Java ve Graphviz kurulu olmalı):

```
java -DPLANTUML_LIMIT_SIZE=10000 -jar plantuml.jar -charset UTF-8 -tpng -o .. *.puml
python gant.py
```
