<script setup lang="ts">
import SliderWithNumber from './components/templates/SliderWithNumber.vue';

</script>

<template>
  <h1>You did it!</h1>
  <p>
    Visit <a href="https://vuejs.org/" target="_blank" rel="noopener">vuejs.org</a> to read the
    documentation
  </p>
  <SliderWithNumber label="Offset X" />
  <SliderWithNumber label="Offset Y" />
  <SliderWithNumber label="Z RE" />
  <SliderWithNumber label="Z IM" />
  <SliderWithNumber label="C RE" />
  <SliderWithNumber label="C IM" />

  <p></p> <!-- Dummy spacer for now -->

  <SliderWithNumber label="Alpha RE" />
  <SliderWithNumber label="Alpha IM" />
  <SliderWithNumber label="Beta RE" />
  <SliderWithNumber label="Beta IM" />
  <SliderWithNumber label="Gamma RE" />
  <SliderWithNumber label="Gamma IM" />

  <p></p> <!-- Dummy spacer for now -->

  <SliderWithNumber label="Z Exponent RE" />
  <SliderWithNumber label="Z Exponent IM" />
  <SliderWithNumber label="C Exponent RE" />
  <SliderWithNumber label="C Exponent IM" />

  <p></p> <!-- Dummy spacer for now -->

  <SliderWithNumber label="Bailout^2" />
  <SliderWithNumber label="Esc. Criteria Coeff." />

  <p></p> <!-- Dummy spacer for now -->

  <SliderWithNumber label="Zoom" :min="-7" :max="7" :step="0.01" :default-value="0"/>
  <SliderWithNumber label="Max Iterations" :min="5" :max="500" :step="1" :default-value="100" />
  <SliderWithNumber label="Gamma Correction" :min="0.15" :max="2" :step="0.05" :default-value="1" />
</template>

<style scoped></style>
