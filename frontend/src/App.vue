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
</template>

<style scoped></style>
