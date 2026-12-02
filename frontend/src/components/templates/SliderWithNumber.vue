<script setup lang="ts">
import { convertToKebabCase } from '@/helpers/ConvertToKebabCase';
import { computed } from 'vue';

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
</script>

<template>
  <div>
    <label :for="labelFormatted">{{ label }}</label>
    <input v-model.number="value" type="range" :id="labelFormatted" :min="min" :max="max" :value="value" step="0.0000001" />
    <input v-model.number="value" type="number" :id="labelFormatted" name="price" :min="min" :max="max" :value="value" step="0.0000001" />
  </div>
</template>

<style scoped>
div {
  display: grid;
  grid-template-columns: repeat(3, max-content);
  align-items: center;
  gap: 1rem;
}
</style>
