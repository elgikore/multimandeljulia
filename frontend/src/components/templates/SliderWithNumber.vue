<script setup lang="ts">
import { clamp } from '@/helpers/clamp';
import { convertToKebabCase } from '@/helpers/ConvertToKebabCase';
import { computed, watch } from 'vue';

const props = withDefaults(
  defineProps<{
    label: string
    min?: number
    max?: number
    defaultValue?: number
  }>(),
  {
    min: -100,
    max: 100,
    defaultValue: 0
  }
)

const value = defineModel<number>({ default: 0 })
const labelFormatted = computed(() => convertToKebabCase(props.label))
value.value = props.defaultValue

// Functions
const increment = () => value.value = Math.min(value.value + 0.0000001, props.max)
const decrement = () => value.value = Math.max(value.value - 0.0000001, props.min)

// Always round off to 7 decimal places and clamp
watch(value, () => {
  value.value = clamp(Number(value.value.toFixed(7)), props.min, props.max)
})
</script>

<template>
  <div class="main-label">
    <label :for="labelFormatted">{{ label }}</label>
    <input v-model.number="value" type="range" :id="labelFormatted" :min="min" :max="max" :value="value" step="0.0000001" />

    <div class="spinner">
      <input v-model.number="value" type="number" :id="labelFormatted" name="price" :min="min" :max="max" :value="value" step="0.0000001" />
      <button type="button" @click="increment()">+</button>
      <button type="button" @click="decrement()">-</button>
    </div>
  </div>
</template>

<style scoped>
.main-label {
  display: grid;
  grid-template-columns: repeat(3, max-content);
  align-items: center;
  gap: 1rem;
}

.spinner {
  display: inline-grid;
  grid-template-columns: 1fr auto auto;
  gap: 2px;
}
</style>
