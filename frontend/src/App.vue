<script setup lang="ts">
import SliderWithNumber from './components/templates/SliderWithNumber.vue'
import type { TabId } from './scripts/tabHeader.ts'
import { tabs } from './scripts/tabHeader.ts'
import { ref } from 'vue'

// Tab header
const activeTab = ref<TabId>('zc')
</script>

<template>
  <h1>You did it!</h1>
  <p>
    Visit <a href="https://vuejs.org/" target="_blank" rel="noopener">vuejs.org</a> to read the
    documentation
  </p>

  <div class="main-pane">
    <div class="tab-header">
      <button v-for="tab in tabs" :key="tab.id" type="button" role="tab" @click="activeTab = tab.id">
        {{ tab.label }}
      </button>
    </div>

    <div class="tab-content">
      <section id="zc" v-show="activeTab === 'zc'" role="tabpanel">
        <SliderWithNumber label="Z RE" />
        <SliderWithNumber label="Z IM" />
        <SliderWithNumber label="C RE" />
        <SliderWithNumber label="C IM" />
      </section>

      <section id="coeff" v-show="activeTab === 'coeff'" role="tabpanel">
        <SliderWithNumber label="Alpha RE" />
        <SliderWithNumber label="Alpha IM" />
        <SliderWithNumber label="Beta RE" />
        <SliderWithNumber label="Beta IM" />
        <SliderWithNumber label="Gamma RE" />
        <SliderWithNumber label="Gamma IM" />
      </section>

      <section id="exponent" v-show="activeTab === 'exponent'" role="tabpanel">
        <SliderWithNumber label="Z Exponent RE" />
        <SliderWithNumber label="Z Exponent IM" />
        <SliderWithNumber label="C Exponent RE" />
        <SliderWithNumber label="C Exponent IM" />
      </section>

      <section id="bailout" v-show="activeTab === 'bailout'" role="tabpanel">
        <SliderWithNumber label="Bailout^2" />
        <SliderWithNumber label="Esc. Criteria Coeff." />
      </section>

      <section id="view" v-show="activeTab === 'view'" role="tabpanel">
        <SliderWithNumber label="Offset X" />
        <SliderWithNumber label="Offset Y" />
        <SliderWithNumber label="Zoom" :min="-7" :max="7" :step="0.01" :default-value="0" />
        <SliderWithNumber label="Max Iterations" :min="1" :max="500" :step="1" :default-value="100" />
        <SliderWithNumber label="Gamma Correction" :min="0.15" :max="2" :step="0.05" :default-value="1" />
      </section>
    </div>
  </div>

  <canvas id="screen" width="640" height="360"></canvas>
</template>

<style scoped>
.main-label {
  display: grid;
  grid-template-columns: 1fr 2fr 1fr;
  align-items: center;
  gap: 1rem;
}

.tab-header {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));

  &>button {
    font-family: 'Press Start 2P', sans-serif;
    border-radius: 0;
    font-size: 24px;
    padding: 2px 16px;
    border-right: 0;

    &:last-of-type {
      border-right: var(--default-border-thin);
    }
  }
}

.main-pane {
  display: grid;
  grid-template-rows: auto 1fr;
  gap: 0.5rem;
}
</style>
