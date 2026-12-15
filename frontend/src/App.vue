<script setup lang="ts">
import SliderWithNumber from './components/templates/SliderWithNumber.vue'



</script>

<template>
  <h1>You did it!</h1>
  <p>
    Visit <a href="https://vuejs.org/" target="_blank" rel="noopener">vuejs.org</a> to read the
    documentation
  </p>

  <div class="tab-header">
    <li data-tab-target="#zc">Z&C</li>
    <li data-tab-target="#coeff">COEFFICIENT</li>
    <li data-tab-target="#exponent">EXPONENT</li>
    <li data-tab-target="#bailout">BAILOUT</li>
    <li data-tab-target="#view">VIEWPORT</li>
  </div>

  <div class="tab-content">
    <div id="zc">
      <SliderWithNumber label="Z RE" />
      <SliderWithNumber label="Z IM" />
      <SliderWithNumber label="C RE" />
      <SliderWithNumber label="C IM" />
    </div>

    <div id="coeff">
      <SliderWithNumber label="Alpha RE" />
      <SliderWithNumber label="Alpha IM" />
      <SliderWithNumber label="Beta RE" />
      <SliderWithNumber label="Beta IM" />
      <SliderWithNumber label="Gamma RE" />
      <SliderWithNumber label="Gamma IM" />
    </div>

    <div id="exponent">
      <SliderWithNumber label="Z Exponent RE" />
      <SliderWithNumber label="Z Exponent IM" />
      <SliderWithNumber label="C Exponent RE" />
      <SliderWithNumber label="C Exponent IM" />
    </div>

    <div id="bailout">
      <SliderWithNumber label="Bailout^2" />
      <SliderWithNumber label="Esc. Criteria Coeff." />
    </div>

    <div id="view">
      <SliderWithNumber label="Offset X" />
      <SliderWithNumber label="Offset Y" />
      <SliderWithNumber label="Zoom" :min="-7" :max="7" :step="0.01" :default-value="0" />
      <SliderWithNumber label="Max Iterations" :min="1" :max="500" :step="1" :default-value="100" />
      <SliderWithNumber label="Gamma Correction" :min="0.15" :max="2" :step="0.05" :default-value="1" />
    </div>
  </div>
</template>

<style scoped>
.main-label {
  display: grid;
  grid-template-columns: 1fr 2fr 1fr;
  align-items: center;
  gap: 1rem;
}

.tab-header>li {
  font-family: 'Press Start 2P', sans-serif;
}
</style>
